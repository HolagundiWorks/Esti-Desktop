namespace Esti.Infrastructure;

public sealed partial class OnlineLink
{
    /// <summary>The script the office runs once in its Supabase SQL editor. Its rules are what enforce the roles.</summary>
    public static string SetupScript(string officeEmail) => $$"""
        -- ESTI connector. Run once in the Supabase SQL editor.
        -- First: turn off new user sign-ups, and create the administrator {{Email(officeEmail)}} under Authentication, Users.
        -- Create one user there for each staff member and contractor, with their email address.

        create table if not exists public.esti_staff (
            email text primary key,
            role text not null check (role in ('viewer', 'estimator', 'manager'))
        );

        create table if not exists public.esti_exchange (
            id uuid primary key default gen_random_uuid(),
            party text not null,
            from_office boolean not null,
            name text not null check (length(name) between 1 and 200),
            content text not null check (length(content) <= 28000000),
            sent_at timestamptz not null default now()
        );

        create table if not exists public.esti_company (
            id integer primary key check (id = 1),
            content text not null check (length(content) <= 28000000),
            revision integer not null default 1,
            updated_by text,
            updated_at timestamptz not null default now()
        );

        create table if not exists public.esti_project (
            id text primary key,
            number text not null default '',
            name text not null default '',
            content text not null check (length(content) <= 28000000),
            revision integer not null default 1,
            held_by text,
            held_on text,
            updated_at timestamptz not null default now()
        );

        -- Previous versions. Only the SQL editor reads them.
        create table if not exists public.esti_project_history (
            project text not null, revision integer not null, content text not null, replaced_by text,
            replaced_at timestamptz not null default now());

        -- The role of the signed-in person; null for contractors and strangers.
        create or replace function public.esti_role() returns text language sql stable security definer set search_path = '' as
            $f$ select case when coalesce(auth.jwt() -> 'app_metadata' ->> 'esti_office', '') = 'true' then 'administrator'
                else (select role from public.esti_staff where email = lower(auth.jwt() ->> 'email')) end $f$;

        create or replace function public.esti_can_edit() returns boolean language sql stable set search_path = '' as
            $f$ select coalesce(public.esti_role() in ('estimator', 'manager', 'administrator'), false) $f$;

        create or replace function public.esti_can_manage() returns boolean language sql stable set search_path = '' as
            $f$ select coalesce(public.esti_role() in ('manager', 'administrator'), false) $f$;

        -- A project's file changes only in the hands of its holder, and only from the latest revision.
        create or replace function public.esti_keep_project() returns trigger language plpgsql security definer set search_path = '' as
            $f$
            begin
                if new.content is distinct from old.content then
                    if old.held_by is distinct from lower(auth.jwt() ->> 'email') or not public.esti_can_edit() then
                        raise exception 'Check the project out before changing it.';
                    end if;
                    if new.revision <> old.revision + 1 then
                        raise exception 'This copy is out of date.';
                    end if;
                    insert into public.esti_project_history (project, revision, content, replaced_by)
                        values (old.id, old.revision, old.content, old.held_by);
                else
                    new.revision := old.revision;
                end if;
                new.updated_at := now();
                return new;
            end
            $f$;

        drop trigger if exists esti_keep_project on public.esti_project;
        create trigger esti_keep_project before update on public.esti_project for each row execute function public.esti_keep_project();

        -- Company records change only from the latest revision, and the previous ones are kept.
        create or replace function public.esti_keep_company() returns trigger language plpgsql security definer set search_path = '' as
            $f$
            begin
                if new.revision <> old.revision + 1 then
                    raise exception 'These company records are out of date.';
                end if;
                insert into public.esti_project_history (project, revision, content, replaced_by)
                    values ('company', old.revision, old.content, lower(auth.jwt() ->> 'email'));
                new.updated_by := lower(auth.jwt() ->> 'email');
                new.updated_at := now();
                return new;
            end
            $f$;

        drop trigger if exists esti_keep_company on public.esti_company;
        create trigger esti_keep_company before update on public.esti_company for each row execute function public.esti_keep_company();

        alter table public.esti_company enable row level security;
        revoke all on public.esti_company from anon, authenticated;
        grant select, insert, update on public.esti_company to authenticated;
        revoke all on function public.esti_keep_company() from public, anon;

        alter table public.esti_staff enable row level security;
        alter table public.esti_exchange enable row level security;
        alter table public.esti_project enable row level security;
        alter table public.esti_project_history enable row level security;
        revoke all on public.esti_staff, public.esti_exchange, public.esti_project, public.esti_project_history from anon, authenticated;
        grant select, insert, update, delete on public.esti_staff to authenticated;
        grant select, insert, delete on public.esti_exchange to authenticated;
        grant select, insert, update on public.esti_project to authenticated;
        revoke all on function public.esti_role(), public.esti_can_edit(), public.esti_can_manage(), public.esti_keep_project() from public, anon;
        grant execute on function public.esti_role(), public.esti_can_edit(), public.esti_can_manage() to authenticated;

        -- People: staff see the list; only the administrator changes it.
        drop policy if exists esti_staff_read on public.esti_staff;
        create policy esti_staff_read on public.esti_staff for select to authenticated using (public.esti_role() is not null);
        drop policy if exists esti_staff_change on public.esti_staff;
        create policy esti_staff_change on public.esti_staff for all to authenticated
            using (public.esti_role() = 'administrator') with check (public.esti_role() = 'administrator');

        -- Documents: managers see all; a contractor only their own.
        drop policy if exists esti_read on public.esti_exchange;
        create policy esti_read on public.esti_exchange for select to authenticated using (
            public.esti_can_manage() or party = lower(auth.jwt() ->> 'email'));
        drop policy if exists esti_send on public.esti_exchange;
        create policy esti_send on public.esti_exchange for insert to authenticated with check (
            from_office = public.esti_can_manage() and (from_office or party = lower(auth.jwt() ->> 'email')));
        drop policy if exists esti_remove on public.esti_exchange;
        create policy esti_remove on public.esti_exchange for delete to authenticated using (public.esti_can_manage());

        -- Projects: all staff read; estimators take free ones; managers may free anyone's.
        drop policy if exists esti_project_read on public.esti_project;
        create policy esti_project_read on public.esti_project for select to authenticated using (public.esti_role() is not null);
        drop policy if exists esti_project_add on public.esti_project;
        create policy esti_project_add on public.esti_project for insert to authenticated with check (
            public.esti_can_edit() and held_by is null);
        drop policy if exists esti_project_change on public.esti_project;
        create policy esti_project_change on public.esti_project for update to authenticated
            using (public.esti_can_manage() or public.esti_can_edit() and (held_by is null or held_by = lower(auth.jwt() ->> 'email')))
            with check (public.esti_can_manage() or public.esti_can_edit() and (held_by is null or held_by = lower(auth.jwt() ->> 'email')));

        -- Company records: staff read; managers change. Contractors see nothing.
        drop policy if exists esti_company_read on public.esti_company;
        create policy esti_company_read on public.esti_company for select to authenticated using (public.esti_role() is not null);
        drop policy if exists esti_company_add on public.esti_company;
        create policy esti_company_add on public.esti_company for insert to authenticated with check (public.esti_can_manage());
        drop policy if exists esti_company_change on public.esti_company;
        create policy esti_company_change on public.esti_company for update to authenticated
            using (public.esti_can_manage()) with check (public.esti_can_manage());

        -- Marks the administrator. Only the database can set this.
        update auth.users set raw_app_meta_data = coalesce(raw_app_meta_data, '{}'::jsonb) || '{"esti_office": true}'
            where lower(email) = '{{Email(officeEmail)}}';

        """;
}
