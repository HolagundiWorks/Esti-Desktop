-- Checks of the ARTO online sync, to run after src/Esti.Infrastructure/Online/site-sync.sql: in the Supabase SQL editor, or
-- locally (see README.md). It acts as made-up people and takes back everything it did, so it can run beside real records.
-- Every line of the result should say ok.

create or replace function pg_temp.act(who uuid, query text) returns jsonb language plpgsql as $f$
declare answer jsonb;
begin
    perform set_config('request.jwt.claims', case when who is null then '' else json_build_object('sub', who, 'role', 'authenticated')::text end, true);
    perform set_config('role', case when who is null then 'anon' else 'authenticated' end, true);
    execute query into answer;
    perform set_config('role', session_user, true);
    return coalesce(answer, 'null');
exception when others then
    return jsonb_build_object('error', sqlerrm);
end $f$;

create or replace function pg_temp.record(id text, revision bigint, changed bigint, title text, status text, reply text,
    deleted boolean default false, locked boolean default false, project text default 'check-a', kind text default 'SNAG') returns jsonb
    language sql as $f$
    select jsonb_build_object('Id', id, 'Project', project, 'Kind', kind, 'By', '', 'Changed', changed, 'Deleted', deleted,
        'Locked', locked, 'Revision', revision, 'Payload', json_build_object('Title', title, 'Status', status, 'Date', '2026-12-25',
        'Steps', json_build_array(), 'Details', json_build_array(), 'Reply', reply, 'Source', json_build_object())::text)
$f$;

create or replace function pg_temp.sync(who uuid, since bigint, variadic records jsonb[] default '{}') returns jsonb language sql as $f$
    select pg_temp.act(who, format('select public.arto_sync(%L::jsonb)', jsonb_build_object('Since', since, 'Records', to_jsonb(records))))
$f$;

create or replace function pg_temp.save(who uuid, variadic records jsonb[]) returns jsonb language sql as $f$
    select pg_temp.act(who, format('select public.arto_office_save(%L::jsonb)', jsonb_build_object('Records', to_jsonb(records))))
$f$;

-- One record as "title | status | reply | deleted | locked".
create or replace function pg_temp.look(this text) returns text language sql as $f$
    select concat_ws(' | ', payload::jsonb ->> 'Title', payload::jsonb ->> 'Status', payload::jsonb ->> 'Reply', deleted, locked) from arto.record where id = this
$f$;

create or replace function pg_temp.rev(this text) returns bigint language sql as $f$ select revision from arto.record where id = this $f$;

create temp table if not exists check_result (n int, result text, about text);
truncate check_result;

do $test$
declare
    office uuid := gen_random_uuid(); ann uuid := gen_random_uuid(); bob uuid := gen_random_uuid(); eve uuid := gen_random_uuid();
    done text[] := '{}'; r jsonb; seen bigint; before bigint; n int; line text;
    now_ms bigint := floor(extract(epoch from clock_timestamp()) * 1000);
    q text;
begin
    begin
        insert into auth.users (id, email) values (office, 'check-office@example.test'), (ann, 'check-ann@example.test'),
            (bob, 'check-bob@example.test'), (eve, 'check-eve@example.test');
        perform arto.make_office('check-office@example.test', 'Check office');
        perform pg_temp.act(office, $$select to_jsonb(public.arto_office_person('check-ann@example.test', 'Check Ann')::text)$$);
        perform pg_temp.act(office, $$select to_jsonb(public.arto_office_person('check-bob@example.test', 'Check Bob')::text)$$);
        perform pg_temp.act(office, $$select to_jsonb(public.arto_office_publish('{"Id":"check-a","Name":"A","Agreements":[{"Rate":100}]}', array['Check Ann','Check Bob'])::text)$$);
        perform pg_temp.act(office, $$select to_jsonb(public.arto_office_publish('{"Id":"check-b","Name":"B"}', array['Check Bob'])::text)$$);

        -- Access
        foreach q in array array['counter', 'person', 'project', 'access', 'record', 'history'] loop
            r := pg_temp.act(ann, format('select to_jsonb(count(*)) from arto.%I', q));
            done := done || format('%s|A person cannot read the table %s directly', r ->> 'error' like 'permission denied%', q);
        end loop;
        done := done || format('%s|A person cannot run the settling function directly',
            pg_temp.act(ann, $$select to_jsonb(arto.next_revision())$$) ->> 'error' like 'permission denied%');
        done := done || format('%s|A person cannot make an office user', pg_temp.act(ann, $$select to_jsonb(arto.make_office('check-ann@example.test','X')::text)$$) ->> 'error' like 'permission denied%');
        r := pg_temp.act(ann, 'select public.arto_projects()');
        done := done || format('%s|A person sees only the projects given to them', r @> '[{"Id":"check-a"}]' and not r @> '[{"Id":"check-b"}]');
        done := done || format('%s|The office sees every project', pg_temp.act(office, 'select public.arto_projects()') @> '[{"Id":"check-a"},{"Id":"check-b"}]');
        foreach q in array array['select public.arto_projects()', $$select public.arto_sync('{"Since":0}')$$, 'select public.arto_me()'] loop
            done := done || format('%s|Someone signed in but not added gets nothing: %s', pg_temp.act(eve, q) ? 'error', split_part(q, '(', 1));
            done := done || format('%s|Someone not signed in gets nothing: %s', pg_temp.act(null, q) ? 'error', split_part(q, '(', 1));
        end loop;
        foreach q in array array[$$select to_jsonb(public.arto_office_publish('{"Id":"check-b","Name":"B"}', array['Check Ann'])::text)$$,
            $$select to_jsonb(public.arto_office_withdraw('check-a')::text)$$, $$select to_jsonb(public.arto_office_person('check-eve@example.test','Eve')::text)$$,
            $$select to_jsonb(public.arto_office_remove_person('Check Bob')::text)$$, 'select public.arto_office_people()',
            $$select public.arto_office_save('{"Records":[]}')$$] loop
            done := done || format('%s|Only the office may use %s', pg_temp.act(ann, q) ->> 'error' = 'Only the office can do this.', substring(q from 'arto_office_\w+'));
        end loop;
        r := pg_temp.sync(ann, 0, pg_temp.record('check-x', 0, now_ms, 'X', 'Open', '', project => 'check-b'));
        done := done || format('%s|A record for a project out of reach is refused', r ? 'error' and pg_temp.look('check-x') is null);

        -- Both ways
        r := pg_temp.sync(ann, 0, pg_temp.record('check-1', 0, 1000, 'Crack', 'Open', ''));
        done := done || format('%s|A new record is stored under the sender''s name', r #>> '{Records,0,By}' = 'Check Ann');
        done := done || format('%s|The sender gets it back letter for letter',
            r #>> '{Records,0,Payload}' = pg_temp.record('check-1', 0, 1000, 'Crack', 'Open', '') ->> 'Payload');
        seen := pg_temp.rev('check-1');
        done := done || format('%s|Another phone on the project receives it', pg_temp.sync(bob, seen - 1) @> '{"Records":[{"Id":"check-1"}]}');
        done := done || format('%s|Nothing older than Since is sent', jsonb_array_length(pg_temp.sync(bob, seen) -> 'Records') = 0);
        done := done || format('%s|A Since from before a restored backup brings everything', pg_temp.sync(bob, seen + 1000000) @> '{"Records":[{"Id":"check-1"}]}');
        perform pg_temp.sync(ann, 0, pg_temp.record('check-1', 0, 5000, 'Crack', 'Open', ''));
        done := done || format('%s|The same change again does nothing', pg_temp.rev('check-1') = seen);

        -- Conflicts. The site and the office each change what the other had not seen.
        perform pg_temp.save(office, pg_temp.record('check-1', seen, 0, 'Crack', 'Open', 'Use grout'));
        r := pg_temp.sync(ann, seen, pg_temp.record('check-1', seen, 6000, 'Crack in wall', 'Open', ''));
        done := done || format('%s|A site edit and an office reply are both kept', pg_temp.look('check-1') = 'Crack in wall | Open | Use grout | f | f');
        done := done || format('%s|The sender receives the joined record', (r #>> '{Records,0,Payload}')::jsonb ->> 'Reply' = 'Use grout');
        seen := pg_temp.rev('check-1');
        perform pg_temp.sync(ann, seen, pg_temp.record('check-1', seen, 7000, 'Crack in wall', 'Closed', 'Use grout'));
        done := done || format('%s|A status closed on site stands', pg_temp.look('check-1') = 'Crack in wall | Closed | Use grout | f | f');
        perform pg_temp.save(office, pg_temp.record('check-1', seen, 0, 'Office title', 'Open', 'Use epoxy'));
        done := done || format('%s|An office reply to an older state does not reopen it or change the content', pg_temp.look('check-1') = 'Crack in wall | Closed | Use epoxy | f | f');
        seen := pg_temp.rev('check-1');
        perform pg_temp.sync(ann, seen, pg_temp.record('check-1', seen, 9000, 'By Ann', 'Closed', 'Use epoxy'));
        r := pg_temp.sync(bob, seen, pg_temp.record('check-1', seen, 8000, 'By Bob', 'Closed', 'Use epoxy'));
        done := done || format('%s|Of two phones'' edits the later one stands', pg_temp.look('check-1') like 'By Ann |%');
        done := done || format('%s|The phone that lost is given the standing record', (r #>> '{Records,0,Payload}')::jsonb ->> 'Title' = 'By Ann');
        select count(*) into n from arto.history where id = 'check-1' and not stood and payload::jsonb ->> 'Title' = 'By Bob';
        done := done || format('%s|The edit that lost is kept', n = 1);
        perform pg_temp.sync(bob, seen, pg_temp.record('check-1', seen, 9500, 'By Bob later', 'Closed', 'Use epoxy'));
        done := done || format('%s|A later edit stands though it had not seen the other', pg_temp.look('check-1') like 'By Bob later |%');
        seen := pg_temp.rev('check-1');
        perform pg_temp.save(office, pg_temp.record('check-1', seen, 0, 'By Bob later', 'Open', 'Use epoxy'));
        perform pg_temp.sync(ann, seen, pg_temp.record('check-1', seen, now_ms + 86400000000, 'By Bob later', 'Open', ''));
        select changed into before from arto.record where id = 'check-1';
        done := done || format('%s|A phone''s clock that is ahead is cut back', before <= now_ms + 60000);

        -- An answer that never arrived
        perform pg_temp.sync(ann, 0, pg_temp.record('check-2', 0, 1000, 'Leak', 'Open', ''));
        seen := pg_temp.rev('check-2');
        perform pg_temp.save(office, pg_temp.record('check-2', seen, 0, 'Leak', 'Open', 'Seen'));
        perform pg_temp.sync(ann, 0, pg_temp.record('check-2', 0, 2000, 'Leak in roof', 'Open', ''));
        done := done || format('%s|A phone that got no answer keeps its edit and the office its reply', pg_temp.look('check-2') = 'Leak in roof | Open | Seen | f | f');
        line := pg_temp.record('check-2', 0, 0, 'Leak in roof', 'Open', 'Seen') ->> 'Payload';
        r := pg_temp.sync(ann, 0, pg_temp.record('check-2', pg_temp.rev('check-2'), 3000, 'Leak in roof', 'Open', 'Seen'));
        done := done || format('%s|A joined record sent back is accepted as the phone writes it',
            exists (select 1 from jsonb_array_elements(r -> 'Records') e where e ->> 'Id' = 'check-2' and e ->> 'Payload' = line));

        -- Deletion
        seen := pg_temp.rev('check-2');
        perform pg_temp.save(office, pg_temp.record('check-2', seen, 0, 'Leak in roof', 'Open', 'Check again'));
        perform pg_temp.sync(ann, seen, pg_temp.record('check-2', seen, 4000, 'Leak in roof', 'Open', 'Seen', deleted => true));
        done := done || format('%s|A deletion on site stands and keeps the office''s reply', pg_temp.look('check-2') = 'Leak in roof | Open | Check again | t | f');
        perform pg_temp.sync(bob, seen, pg_temp.record('check-2', seen, 5000, 'Leak by Bob', 'Open', 'Seen'));
        done := done || format('%s|An edit by someone who had not seen the deletion does not undo it', pg_temp.look('check-2') = 'Leak by Bob | Open | Check again | t | f');

        -- Bills
        perform pg_temp.sync(ann, 0, pg_temp.record('check-3', 0, 1000, 'Bill', 'Sent', '', locked => true, kind => 'BILL'));
        done := done || format('%s|A phone cannot lock a record', pg_temp.look('check-3') like '% | f | f');
        seen := pg_temp.rev('check-3');
        perform pg_temp.sync(ann, 0, pg_temp.record('check-3', seen, 2000, 'Bill, more', 'Sent', '', kind => 'BILL'));
        r := pg_temp.save(office, pg_temp.record('check-3', seen, 0, 'Bill', 'Taken', 'RA 4', locked => true, kind => 'BILL'));
        done := done || format('%s|The office cannot take a bill that changed since it looked', r ? 'error' and pg_temp.look('check-3') = 'Bill, more | Sent |  | f | f');
        seen := pg_temp.rev('check-3');
        perform pg_temp.save(office, pg_temp.record('check-3', seen, 0, 'Bill, more', 'Taken', 'RA 4', locked => true, kind => 'BILL'));
        perform pg_temp.sync(ann, 0, pg_temp.record('check-3', seen, 3000, 'Bill, changed', 'Sent', '', kind => 'BILL'));
        perform pg_temp.sync(ann, 0, pg_temp.record('check-3', seen, 3000, 'Bill, more', 'Sent', '', deleted => true, kind => 'BILL'));
        done := done || format('%s|A bill the office took cannot be changed or deleted on site', pg_temp.look('check-3') = 'Bill, more | Taken | RA 4 | f | t');
        done := done || format('%s|A record cannot move to another project', pg_temp.sync(bob, 0, pg_temp.record('check-3', seen, 1, 'B', '', '', project => 'check-b', kind => 'BILL')) ? 'error');

        -- Passed on by the office over Wi-Fi
        r := pg_temp.act(office, format('select public.arto_sync(%L)', jsonb_build_object('Since', 0, 'For', 'Check Ann',
            'Records', jsonb_build_array(pg_temp.record('check-4', 0, 1000, 'Over Wi-Fi', 'Open', '')))));
        select count(*) into n from arto.record where id = 'check-4' and author = 'Check Ann';
        done := done || format('%s|The office passes on a change under the person''s name', n = 1);
        seen := pg_temp.rev('check-4');
        perform pg_temp.sync(ann, 0, pg_temp.record('check-4', 0, 1500, 'Over Wi-Fi', 'Open', ''));
        done := done || format('%s|The same change from the phone itself then does nothing', pg_temp.rev('check-4') = seen);
        r := pg_temp.act(office, format('select public.arto_sync(%L)', jsonb_build_object('Since', 0, 'For', 'Check Ann',
            'Records', jsonb_build_array(pg_temp.record('check-5', 0, 1000, 'X', 'Open', '', project => 'check-b')))));
        done := done || format('%s|The office cannot pass on what the person could not send', r ? 'error');
        r := pg_temp.act(ann, format('select public.arto_sync(%L)', jsonb_build_object('Since', 0, 'For', 'Check Bob',
            'Records', jsonb_build_array(pg_temp.record('check-6', 0, 1000, 'X', 'Open', '')))));
        select count(*) into n from arto.record where id = 'check-6' and author = 'Check Ann';
        done := done || format('%s|A person cannot send under another''s name', n = 1);

        -- Bad messages
        done := done || format('%s|A damaged record is refused', pg_temp.sync(ann, 0, pg_temp.record('check-7', 0, 1, 'T', '', '') || '{"Payload":"{"}') ->> 'error' = 'A site record is not valid.');
        done := done || format('%s|A record without a title is refused', pg_temp.sync(ann, 0, pg_temp.record('check-7', 0, 1, ' ', '', '')) ->> 'error' = 'A site record has no title.');
        r := pg_temp.sync(ann, 0, pg_temp.record('check-8', 0, 1, 'Good', '', ''), pg_temp.record('check-9', 0, 1, '', '', ''));
        done := done || format('%s|One bad record leaves nothing half stored', pg_temp.look('check-8') is null);

        -- Signals
        select count(*) into n from realtime.messages where topic = 'arto:' || bob and event = 'changed';
        done := done || format('%s|A change is signalled to the others on the project', n > 0);
        select count(*) into n from realtime.messages where topic = 'arto:' || eve;
        done := done || format('%s|No signal goes to someone without access', n = 0);
        select count(*) into n from realtime.messages where topic like 'arto:%' and payload::text like '%Crack%';
        done := done || format('%s|A signal carries nothing of the record', n = 0);
        perform set_config('realtime.topic', 'arto:' || bob, true);
        r := pg_temp.act(ann, 'select to_jsonb(count(*)) from realtime.messages');
        done := done || format('%s|A person cannot listen to another''s signals', r = '0');
        perform set_config('realtime.topic', 'arto:' || ann, true);
        r := pg_temp.act(ann, 'select to_jsonb(count(*)) from realtime.messages');
        done := done || format('%s|A person can listen to their own', not r ? 'error' and r <> '0');
        r := pg_temp.act(ann, format('insert into realtime.messages (topic, extension) values (%L, ''broadcast'') returning to_jsonb(topic)', 'arto:' || ann));
        done := done || format('%s|A person cannot send signals', r ? 'error');

        -- Access that ends
        perform pg_temp.act(office, $$select to_jsonb(public.arto_office_publish('{"Id":"check-a","Name":"A"}', array['Check Bob'])::text)$$);
        r := pg_temp.sync(ann, 0);
        done := done || format('%s|Someone taken off a project gets nothing more of it', not r ? 'error' and jsonb_array_length(r -> 'Records') = 0);
        perform pg_temp.act(office, $$select to_jsonb(public.arto_office_remove_person('Check Bob')::text)$$);
        done := done || format('%s|A person who is removed gets nothing more', pg_temp.sync(bob, 0) ? 'error');
        perform pg_temp.act(office, $$select to_jsonb(public.arto_office_withdraw('check-a')::text)$$);
        done := done || format('%s|A withdrawn project keeps its records for the office', pg_temp.sync(office, 0) @> '{"Records":[{"Id":"check-1"}]}'
            and not pg_temp.act(office, 'select public.arto_projects()') @> '[{"Id":"check-a"}]');
        raise exception 'take it back' using errcode = 'AR000';
    exception
        when sqlstate 'AR000' then null;
        when others then done := done || format('f|The checks stopped: %s', sqlerrm);
    end;
    insert into check_result select i, case when split_part(item, '|', 1) = 't' then 'ok' else 'FAILED' end, substr(item, strpos(item, '|') + 1)
        from unnest(done) with ordinality as all_items (item, i);
end $test$;

select n, result, about from check_result order by result = 'ok', n;
