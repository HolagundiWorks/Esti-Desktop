-- ARTO online sync: the database side. Run it in the SQL editor of the office's own Supabase project; running it again is safe.
-- First, under Authentication: turn off new user sign-ups, and add one user for the office and one for each person.
-- Then name the office user, with their email and the name to show:
--     select arto.make_office('office@example.com', 'Office');
-- The office adds everyone else from ARTO Admin. This file holds no keys, and none belong in it.
--
-- The apps call the arto_ functions in public and nothing else. The tables are in a schema the web API does not serve, and no
-- signed-in user may touch them directly. A record has the same form as on the office Wi-Fi (SiteRecords.cs).

begin;

create schema if not exists arto;
revoke all on schema arto from public, anon, authenticated;

-- The number of the last change. Its row is locked while changes are stored, so nobody can see a later number before an
-- earlier one. After a backup is restored, give `store` a new value: the apps then send everything again.
create table if not exists arto.counter (
    one boolean primary key default true check (one),
    last bigint not null default 0,
    store uuid not null default gen_random_uuid()
);
insert into arto.counter default values on conflict do nothing;

create table if not exists arto.person (
    user_id uuid primary key references auth.users (id) on delete cascade,
    name text not null check (length(trim(name)) between 1 and 80),
    office boolean not null default false
);
create unique index if not exists person_name on arto.person (lower(name));

-- What a phone needs to measure a project's bills. Published by the office; null when it was withdrawn.
create table if not exists arto.project (
    id text primary key check (length(id) between 1 and 80),
    content jsonb
);

-- Nobody but the office reaches a project without a row here.
create table if not exists arto.access (
    project text not null references arto.project (id) on delete cascade,
    user_id uuid not null references arto.person (user_id) on delete cascade,
    primary key (project, user_id)
);
create index if not exists access_user on arto.access (user_id);

-- The payload is text, because a phone compares it letter for letter with what it sent.
create table if not exists arto.record (
    id text primary key,
    project text not null references arto.project (id),
    kind text not null,
    changed bigint not null,
    author text not null,
    deleted boolean not null,
    locked boolean not null,
    revision bigint not null unique,
    payload text not null,
    content_changed bigint not null,
    status_changed bigint not null,
    reply_changed bigint not null
);
create index if not exists record_project on arto.record (project, revision);

-- Every state a record had, and with `stood` false each change that did not stand or not all of it.
create table if not exists arto.history (
    number bigint generated always as identity primary key,
    id text not null,
    revision bigint not null,
    changed bigint not null,
    author text not null,
    deleted boolean not null,
    locked boolean not null,
    stood boolean not null,
    payload text not null,
    stored timestamptz not null default now()
);
create index if not exists history_record on arto.history (id, revision);

-- A second wall: no policy means no row for anyone who is not the owner.
alter table arto.counter enable row level security;
alter table arto.person enable row level security;
alter table arto.project enable row level security;
alter table arto.access enable row level security;
alter table arto.record enable row level security;
alter table arto.history enable row level security;
revoke all on all tables in schema arto from public, anon, authenticated;

-- Who is asking

create or replace function arto.asking() returns arto.person language plpgsql stable set search_path = '' as $f$
declare found_person arto.person;
begin
    select * into found_person from arto.person where user_id = auth.uid();
    if not found then raise exception 'The office has not given you access.' using errcode = '42501'; end if;
    return found_person;
end $f$;

create or replace function arto.asking_office() returns arto.person language plpgsql stable set search_path = '' as $f$
declare found_person arto.person := arto.asking();
begin
    if not found_person.office then raise exception 'Only the office can do this.' using errcode = '42501'; end if;
    return found_person;
end $f$;

create or replace function arto.named(called text) returns arto.person language plpgsql stable set search_path = '' as $f$
declare found_person arto.person;
begin
    select * into found_person from arto.person where lower(name) = lower(trim(called));
    if not found then raise exception 'There is no person of that name.'; end if;
    return found_person;
end $f$;

create or replace function arto.may_reach(who arto.person, wanted text) returns boolean language sql stable set search_path = '' as $f$
    select exists (select 1 from arto.project where id = wanted)
        and (who.office or exists (select 1 from arto.access where project = wanted and user_id = who.user_id))
$f$;

-- Settling

create or replace function arto.keep(id text, revision bigint, changed bigint, author text, deleted boolean, locked boolean,
    stood boolean, payload text) returns void language sql set search_path = '' as $f$
    insert into arto.history (id, revision, changed, author, deleted, locked, stood, payload)
        values ($1, $2, $3, $4, $5, $6, $7, $8)
$f$;

create or replace function arto.next_revision() returns bigint language sql set search_path = '' as $f$
    update arto.counter set last = last + 1 returning last
$f$;

-- One changed record. What it was changed from is known by its Revision, so a record is settled in three parts: the content,
-- the status and the reply. A part only one side changed is taken from that side. Where both changed it, the later stands.
-- The caller holds the counter.
create or replace function arto.settle(sent jsonb, who arto.person, from_office boolean) returns void
    language plpgsql set search_path = '' as $f$
declare
    this_id text := sent ->> 'Id';
    this_project text := sent ->> 'Project';
    this_kind text := sent ->> 'Kind';
    this_payload text := sent ->> 'Payload';
    clock bigint := floor(extract(epoch from clock_timestamp()) * 1000);
    at bigint; seen bigint; gone boolean; lock boolean;
    held arto.record;
    base jsonb; base_gone boolean;
    a jsonb; b jsonb;
    -- What stands, and whether something sent gave way.
    content jsonb; status jsonb; reply text; result jsonb; result_text text; result_gone boolean;
    lost boolean := false;
    parts constant text[] := array['Status', 'Steps', 'Reply'];
begin
    begin
        a := this_payload::jsonb;
        at := (sent ->> 'Changed')::bigint;
        seen := coalesce((sent ->> 'Revision')::bigint, 0);
        gone := coalesce((sent ->> 'Deleted')::boolean, false);
        lock := from_office and coalesce((sent ->> 'Locked')::boolean, false);
    exception when data_exception then
        raise exception 'A site record is not valid.';
    end;
    if coalesce(length(trim(this_id)), 0) not between 1 and 80 or coalesce(length(trim(this_kind)), 0) not between 1 and 40
        or a is null or jsonb_typeof(a) <> 'object' or length(this_payload) > 1048576 or at is null or at < 0 or seen < 0 then
        raise exception 'A site record is not valid.';
    end if;
    if coalesce(trim(a ->> 'Title'), '') = '' then raise exception 'A site record has no title.'; end if;
    if this_project is null or not arto.may_reach(who, this_project) then
        raise exception 'A site record is for a project you cannot reach.' using errcode = '42501';
    end if;
    -- A clock that is ahead must not win every later change by that.
    at := case when from_office then clock else least(at, clock) end;

    select * into held from arto.record where id = this_id;
    if not found then
        if from_office then raise exception 'That site record is no longer there.'; end if;
        seen := arto.next_revision();
        insert into arto.record values (this_id, this_project, this_kind, at, who.name, gone, false, seen, this_payload, at, at, at);
        perform arto.keep(this_id, seen, at, who.name, gone, false, true, this_payload);
        return;
    end if;
    if held.project <> this_project or held.kind <> this_kind then
        raise exception 'A site record cannot move to another project or kind.';
    end if;

    b := held.payload::jsonb;
    if a = b and gone = held.deleted and (not from_office or lock = held.locked) then
        -- The same again. The sender's own spelling is kept, or it would take it for a difference and send it for ever.
        if not from_office and this_payload <> held.payload then
            update arto.record set payload = this_payload where id = this_id;
        end if;
        return;
    end if;
    if not from_office and held.locked then
        perform arto.keep(this_id, seen, at, who.name, gone, false, false, this_payload);
        return;
    end if;
    -- Nobody takes a bill they have not seen as it is now.
    if from_office and lock <> held.locked and seen <> held.revision then
        raise exception 'This record changed on site. Reopen it.';
    end if;

    -- A sender that never got an answer does not know a revision. It started from the first state, which it made.
    select payload::jsonb, deleted into base, base_gone from arto.history
        where id = this_id and stood and revision <= seen order by revision desc limit 1;
    if not found then
        select payload::jsonb, deleted into strict base, base_gone from arto.history
            where id = this_id and stood order by revision limit 1;
    end if;

    content := b - parts;
    if not from_office and (a - parts) <> content and (a - parts) <> (base - parts) then
        if content = (base - parts) or at >= held.content_changed then content := a - parts; else lost := true; end if;
    end if;
    status := jsonb_build_object('Status', b -> 'Status', 'Steps', b -> 'Steps');
    if (a ->> 'Status') is distinct from (b ->> 'Status') and (a ->> 'Status') is distinct from (base ->> 'Status') then
        if (b ->> 'Status') is not distinct from (base ->> 'Status') or at >= held.status_changed then
            status := jsonb_build_object('Status', a -> 'Status', 'Steps', a -> 'Steps');
        else lost := true; end if;
    end if;
    reply := coalesce(b ->> 'Reply', '');
    if coalesce(a ->> 'Reply', '') <> reply and coalesce(a ->> 'Reply', '') <> coalesce(base ->> 'Reply', '') then
        if reply = coalesce(base ->> 'Reply', '') or at >= held.reply_changed then reply := coalesce(a ->> 'Reply', '');
        else lost := true; end if;
    end if;
    -- A deletion stands against changes by those who had not seen it.
    result_gone := case when gone = base_gone then held.deleted else gone end;
    lock := case when from_office then lock else held.locked end;

    if lost then perform arto.keep(this_id, seen, at, who.name, gone, false, false, this_payload); end if;
    result := content || status || jsonb_build_object('Reply', reply);
    -- As it was written, where one side's copy is what stands.
    result_text := case
        when result = a || jsonb_build_object('Status', a -> 'Status', 'Steps', a -> 'Steps', 'Reply', coalesce(a ->> 'Reply', '')) then this_payload
        when result = b || jsonb_build_object('Status', b -> 'Status', 'Steps', b -> 'Steps', 'Reply', coalesce(b ->> 'Reply', '')) then held.payload
        else result::text end;
    if result_text::jsonb = b and result_gone = held.deleted and lock = held.locked then return; end if;

    seen := arto.next_revision();
    update arto.record set changed = at, author = who.name, deleted = result_gone, locked = lock, revision = seen, payload = result_text,
        content_changed = case when content <> b - parts then at else content_changed end,
        status_changed = case when (status ->> 'Status') is distinct from (b ->> 'Status') then at else status_changed end,
        reply_changed = case when reply <> coalesce(b ->> 'Reply', '') then at else reply_changed end
        where id = this_id;
    perform arto.keep(this_id, seen, at, who.name, result_gone, lock, true, result_text);
end $f$;

create or replace function arto.as_sent(one arto.record) returns jsonb language sql immutable set search_path = '' as $f$
    select jsonb_build_object('Id', one.id, 'Project', one.project, 'Kind', one.kind, 'Changed', one.changed, 'By', one.author,
        'Deleted', one.deleted, 'Locked', one.locked, 'Revision', one.revision, 'Payload', one.payload)
$f$;

create or replace function arto.records_of(request jsonb) returns jsonb language plpgsql immutable set search_path = '' as $f$
declare records jsonb := coalesce(nullif(request -> 'Records', 'null'), '[]');
begin
    if jsonb_typeof(records) <> 'array' then raise exception 'A site record is not valid.'; end if;
    if jsonb_array_length(records) > 5000 then raise exception 'Too many site records at once.'; end if;
    return records;
end $f$;

-- Tells the office and everyone in these projects that something is new, and not what. Each person has one topic of their own,
-- so nothing more reaches someone whose access has ended.
create or replace function arto.signal(projects text[]) returns void language plpgsql set search_path = '' as $f$
declare who uuid;
begin
    for who in select user_id from arto.person where office union select user_id from arto.access where project = any (projects) loop
        perform realtime.send('{}'::jsonb, 'changed', 'arto:' || who, true);
    end loop;
exception when others then
    -- A change is stored even if it cannot be announced; the apps also ask now and then.
    raise warning 'ARTO signal: %', sqlerrm;
end $f$;

-- What the apps call

-- Stores what a phone changed, then gives everything newer than Since, and each record it sent as it now stands.
-- The office passes on what reached it over Wi-Fi with For, the name of the person who sent it.
create or replace function public.arto_sync(request jsonb) returns jsonb language plpgsql security definer set search_path = '' as $f$
declare
    who arto.person := arto.asking();
    sender arto.person := who;
    records jsonb := arto.records_of(request);
    since bigint := coalesce((request ->> 'Since')::bigint, 0);
    one jsonb; now_at bigint; before bigint; this_store uuid; ids text[]; found_records jsonb;
begin
    if jsonb_array_length(records) = 0 then
        select last, store into now_at, this_store from arto.counter for share;
    else
        if who.office then
            if request ->> 'For' is null then raise exception 'Say whose changes these are.'; end if;
            sender := arto.named(request ->> 'For');
        end if;
        select last, store into before, this_store from arto.counter for update;
        for one in select value from jsonb_array_elements(records) loop perform arto.settle(one, sender, false); end loop;
        select last into now_at from arto.counter;
        select array_agg(value ->> 'Id') into ids from jsonb_array_elements(records);
        if now_at > before then
            perform arto.signal(array(select distinct project from arto.record where revision > before));
        end if;
    end if;
    -- A store restored from a backup can be behind the phone, which then needs everything.
    if since > now_at then since := 0; end if;
    select coalesce(jsonb_agg(arto.as_sent(r) order by r.revision), '[]') into found_records from arto.record r
        where (r.revision > since or r.id = any (ids))
            and (who.office or r.project in (select project from arto.access where user_id = who.user_id));
    return jsonb_build_object('Since', now_at, 'Store', this_store, 'Records', found_records);
end $f$;

create or replace function public.arto_projects() returns jsonb language plpgsql stable security definer set search_path = '' as $f$
declare who arto.person := arto.asking();
begin
    return (select coalesce(jsonb_agg(p.content order by p.id), '[]') from arto.project p
        where p.content is not null and arto.may_reach(who, p.id));
end $f$;

create or replace function public.arto_me() returns jsonb language plpgsql stable security definer set search_path = '' as $f$
declare who arto.person := arto.asking();
begin
    return jsonb_build_object('Name', who.name, 'Office', who.office);
end $f$;

-- A status, a reply, a lock or a deletion by the office. The content is the site's and stays as it is.
create or replace function public.arto_office_save(request jsonb) returns jsonb language plpgsql security definer set search_path = '' as $f$
declare
    who arto.person := arto.asking_office();
    records jsonb := arto.records_of(request);
    one jsonb; before bigint;
begin
    select last into before from arto.counter for update;
    for one in select value from jsonb_array_elements(records) loop perform arto.settle(one, who, true); end loop;
    if exists (select 1 from arto.record where revision > before) then
        perform arto.signal(array(select distinct project from arto.record where revision > before));
    end if;
    return (select coalesce(jsonb_agg(arto.as_sent(r) order by r.revision), '[]') from arto.record r
        where r.id in (select value ->> 'Id' from jsonb_array_elements(records)));
end $f$;

-- Publishes a project with its frozen agreements, and sets who reaches it: exactly the people named.
create or replace function public.arto_office_publish(content jsonb, people text[]) returns void
    language plpgsql security definer set search_path = '' as $f$
declare this_id text := content ->> 'Id'; called text; allowed uuid[] := '{}'; earlier uuid[];
begin
    perform arto.asking_office();
    if coalesce(trim(this_id), '') = '' or coalesce(trim(content ->> 'Name'), '') = '' then raise exception 'The project is not valid.'; end if;
    foreach called in array coalesce(people, '{}') loop allowed := allowed || (arto.named(called)).user_id; end loop;
    insert into arto.project values (this_id, content) on conflict (id) do update set content = excluded.content;
    select array_agg(user_id) into earlier from arto.access where project = this_id;
    delete from arto.access where project = this_id and user_id <> all (allowed);
    insert into arto.access select this_id, user_id from unnest(allowed) user_id on conflict do nothing;
    perform arto.signal(array[this_id]);
end $f$;

-- Takes a project offline. Its records stay for the office.
create or replace function public.arto_office_withdraw(project_id text) returns void
    language plpgsql security definer set search_path = '' as $f$
begin
    perform arto.asking_office();
    delete from arto.access where project = project_id;
    update arto.project set content = null where id = project_id;
end $f$;

-- Lets a user made under Authentication take part, or renames them.
create or replace function public.arto_office_person(email text, name text) returns void
    language plpgsql security definer set search_path = '' as $f$
declare found_id uuid;
begin
    perform arto.asking_office();
    select u.id into found_id from auth.users u where lower(u.email) = lower(trim($1));
    if not found then raise exception 'Add this email under Authentication, Users first.'; end if;
    insert into arto.person (user_id, name) values (found_id, trim($2)) on conflict (user_id) do update set name = excluded.name;
end $f$;

create or replace function public.arto_office_remove_person(name text) returns void
    language plpgsql security definer set search_path = '' as $f$
declare found_person arto.person;
begin
    perform arto.asking_office();
    found_person := arto.named($1);
    if found_person.office then raise exception 'The office user is changed in the database itself.'; end if;
    delete from arto.person where user_id = found_person.user_id;
end $f$;

create or replace function public.arto_office_people() returns jsonb language plpgsql stable security definer set search_path = '' as $f$
begin
    perform arto.asking_office();
    return (select coalesce(jsonb_agg(jsonb_build_object('Name', p.name, 'Email', u.email, 'Office', p.office,
            'Projects', (select coalesce(jsonb_agg(a.project order by a.project), '[]') from arto.access a where a.user_id = p.user_id))
            order by p.name), '[]')
        from arto.person p join auth.users u on u.id = p.user_id);
end $f$;

-- Only for the SQL editor: no app can make an office user.
create or replace function arto.make_office(email text, name text) returns void language plpgsql set search_path = '' as $f$
declare found_id uuid;
begin
    select u.id into found_id from auth.users u where lower(u.email) = lower(trim($1));
    if not found then raise exception 'Add this email under Authentication, Users first.'; end if;
    insert into arto.person values (found_id, trim($2), true) on conflict (user_id) do update set name = excluded.name, office = true;
end $f$;

-- Supabase lets everyone run a new function in public, so this is taken back for each.
revoke all on all functions in schema arto from public, anon, authenticated;
do $do$
declare one regprocedure;
begin
    for one in select p.oid::regprocedure from pg_proc p where p.pronamespace = 'public'::regnamespace and p.proname like 'arto\_%' loop
        execute format('revoke all on function %s from public, anon, authenticated', one);
        execute format('grant execute on function %s to authenticated', one);
    end loop;
end $do$;

-- A person hears their own topic and can send to none.
drop policy if exists arto_hear on realtime.messages;
create policy arto_hear on realtime.messages for select to authenticated
    using (realtime.messages.extension = 'broadcast' and (select realtime.topic()) = 'arto:' || (select auth.uid()));

commit;
