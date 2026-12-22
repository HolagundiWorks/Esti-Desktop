-- ESTI connector: role checks. Run in the Supabase SQL editor after the setup script saved from the Connector page.
-- It acts as made-up people, records what each could do, and removes its own test rows.
create temp table if not exists esti_result (n int, check_name text, result text);
truncate esti_result;

do $test$
declare
    hits int;
    outcome jsonb := '[]';

    viewer constant text := 'selftest-viewer@example.test';
    est constant text := 'selftest-estimator@example.test';
    other constant text := 'selftest-other@example.test';
    manager constant text := 'selftest-manager@example.test';
    admin constant text := 'selftest-admin@example.test';
    builder constant text := 'selftest-contractor@example.test';
    test_id constant text := 'esti-selftest';
begin
    delete from public.esti_staff where email like 'selftest-%';
    delete from public.esti_project where id like 'esti-selftest%';
    delete from public.esti_project_history where project like 'esti-selftest%';
    delete from public.esti_exchange where party like 'selftest-%';
    insert into public.esti_staff values (viewer, 'viewer'), (est, 'estimator'), (other, 'estimator'), (manager, 'manager');
    insert into public.esti_project (id, content) values (test_id, 'one');
    perform set_config('role', 'authenticated', true);

    perform set_config('request.jwt.claims', json_build_object('email', viewer)::text, true);
    select count(*) into hits from public.esti_project where id = test_id;
    outcome := outcome || jsonb_build_object('c', 'Viewer reads shared projects', 'ok', hits = 1);
    update public.esti_project set held_by = viewer where id = test_id;
    get diagnostics hits = row_count;
    outcome := outcome || jsonb_build_object('c', 'Viewer cannot check out', 'ok', hits = 0);
    begin
        insert into public.esti_project (id, content) values (test_id || '-v', 'x');
        outcome := outcome || jsonb_build_object('c', 'Viewer cannot share a project', 'ok', false);
    exception when others then
        outcome := outcome || jsonb_build_object('c', 'Viewer cannot share a project', 'ok', true);
    end;

    perform set_config('request.jwt.claims', json_build_object('email', est)::text, true);
    update public.esti_project set held_by = est where id = test_id and held_by is null;
    get diagnostics hits = row_count;
    outcome := outcome || jsonb_build_object('c', 'Estimator checks out a free project', 'ok', hits = 1);

    perform set_config('request.jwt.claims', json_build_object('email', other)::text, true);
    update public.esti_project set held_by = other where id = test_id;
    get diagnostics hits = row_count;
    outcome := outcome || jsonb_build_object('c', 'A second estimator cannot take it', 'ok', hits = 0);

    perform set_config('request.jwt.claims', json_build_object('email', manager)::text, true);
    begin
        update public.esti_project set content = 'manager', revision = 2 where id = test_id;
        outcome := outcome || jsonb_build_object('c', 'Manager cannot change a file someone else holds', 'ok', false);
    exception when others then
        outcome := outcome || jsonb_build_object('c', 'Manager cannot change a file someone else holds', 'ok', true);
    end;

    perform set_config('request.jwt.claims', json_build_object('email', est)::text, true);
    begin
        update public.esti_project set content = 'stale', revision = 7 where id = test_id;
        outcome := outcome || jsonb_build_object('c', 'An out-of-date copy is refused', 'ok', false);
    exception when others then
        outcome := outcome || jsonb_build_object('c', 'An out-of-date copy is refused', 'ok', true);
    end;
    update public.esti_project set content = 'two', revision = 2, held_by = null where id = test_id and held_by = est;
    get diagnostics hits = row_count;
    outcome := outcome || jsonb_build_object('c', 'The holder checks in the next revision', 'ok', hits = 1);

    update public.esti_project set held_by = est where id = test_id;
    perform set_config('request.jwt.claims', json_build_object('email', manager)::text, true);
    update public.esti_project set held_by = null where id = test_id;
    get diagnostics hits = row_count;
    outcome := outcome || jsonb_build_object('c', 'Manager releases another person''s check-out', 'ok', hits = 1);

    perform set_config('request.jwt.claims', json_build_object('email', est)::text, true);
    begin
        insert into public.esti_staff values ('selftest-extra@example.test', 'manager');
        outcome := outcome || jsonb_build_object('c', 'Estimator cannot add staff', 'ok', false);
    exception when others then
        outcome := outcome || jsonb_build_object('c', 'Estimator cannot add staff', 'ok', true);
    end;
    update public.esti_staff set role = 'manager' where email = est;
    get diagnostics hits = row_count;
    outcome := outcome || jsonb_build_object('c', 'Estimator cannot raise their own role', 'ok', hits = 0);

    perform set_config('request.jwt.claims', json_build_object('email', admin, 'app_metadata', json_build_object('esti_office', true))::text, true);
    begin
        insert into public.esti_staff values ('selftest-extra@example.test', 'viewer');
        outcome := outcome || jsonb_build_object('c', 'Administrator adds staff', 'ok', true);
    exception when others then
        outcome := outcome || jsonb_build_object('c', 'Administrator adds staff', 'ok', false);
    end;

    perform set_config('request.jwt.claims', json_build_object('email', builder)::text, true);
    select count(*) into hits from public.esti_project;
    outcome := outcome || jsonb_build_object('c', 'Contractor sees no projects', 'ok', hits = 0);
    select count(*) into hits from public.esti_staff;
    outcome := outcome || jsonb_build_object('c', 'Contractor sees no staff list', 'ok', hits = 0);
    begin
        insert into public.esti_exchange (party, from_office, name, content) values (builder, false, 'bid', 'x');
        outcome := outcome || jsonb_build_object('c', 'Contractor sends a document', 'ok', true);
    exception when others then
        outcome := outcome || jsonb_build_object('c', 'Contractor sends a document', 'ok', false);
    end;
    begin
        insert into public.esti_exchange (party, from_office, name, content) values ('selftest-rival@example.test', false, 'x', 'x');
        outcome := outcome || jsonb_build_object('c', 'Contractor cannot send as someone else', 'ok', false);
    exception when others then
        outcome := outcome || jsonb_build_object('c', 'Contractor cannot send as someone else', 'ok', true);
    end;

    perform set_config('request.jwt.claims', json_build_object('email', 'selftest-rival@example.test')::text, true);
    select count(*) into hits from public.esti_exchange where party = builder;
    outcome := outcome || jsonb_build_object('c', 'Another contractor cannot read it', 'ok', hits = 0);
    perform set_config('request.jwt.claims', json_build_object('email', est)::text, true);
    select count(*) into hits from public.esti_exchange where party = builder;
    outcome := outcome || jsonb_build_object('c', 'Estimator cannot read documents', 'ok', hits = 0);
    perform set_config('request.jwt.claims', json_build_object('email', manager)::text, true);
    select count(*) into hits from public.esti_exchange where party = builder;
    outcome := outcome || jsonb_build_object('c', 'Manager reads the document', 'ok', hits = 1);

    -- Company records, undone afterwards so that real ones are untouched.
    begin
        perform set_config('role', 'none', true);
        delete from public.esti_company;
        perform set_config('role', 'authenticated', true);
        perform set_config('request.jwt.claims', json_build_object('email', est)::text, true);
        begin
            insert into public.esti_company (id, content) values (1, 'x');
            outcome := outcome || jsonb_build_object('c', 'Estimator cannot share company records', 'ok', false);
        exception when others then
            outcome := outcome || jsonb_build_object('c', 'Estimator cannot share company records', 'ok', true);
        end;
        perform set_config('request.jwt.claims', json_build_object('email', manager)::text, true);
        insert into public.esti_company (id, content) values (1, 'one');
        begin
            update public.esti_company set content = 'stale', revision = 5 where id = 1;
            outcome := outcome || jsonb_build_object('c', 'Out-of-date company records are refused', 'ok', false);
        exception when others then
            outcome := outcome || jsonb_build_object('c', 'Out-of-date company records are refused', 'ok', true);
        end;
        update public.esti_company set content = 'two', revision = 2 where id = 1;
        get diagnostics hits = row_count;
        outcome := outcome || jsonb_build_object('c', 'Manager updates company records', 'ok', hits = 1);
        perform set_config('request.jwt.claims', json_build_object('email', viewer)::text, true);
        select count(*) into hits from public.esti_company;
        outcome := outcome || jsonb_build_object('c', 'Viewer reads company records', 'ok', hits = 1);
        perform set_config('request.jwt.claims', json_build_object('email', builder)::text, true);
        select count(*) into hits from public.esti_company;
        outcome := outcome || jsonb_build_object('c', 'Contractor cannot read company records', 'ok', hits = 0);
        raise exception 'undo';
    exception when raise_exception then
        if sqlerrm <> 'undo' then raise; end if;
    end;

    perform set_config('role', 'anon', true);
    begin
        select count(*) into hits from public.esti_project;
        outcome := outcome || jsonb_build_object('c', 'Nobody reads without signing in', 'ok', false);
    exception when others then
        outcome := outcome || jsonb_build_object('c', 'Nobody reads without signing in', 'ok', true);
    end;

    perform set_config('role', 'none', true);
    select count(*) into hits from public.esti_project_history where esti_project_history.project = 'esti-selftest';
    outcome := outcome || jsonb_build_object('c', 'The replaced version is kept in history', 'ok', hits = 1);
    select count(*) into hits from auth.users where raw_app_meta_data ->> 'esti_office' = 'true';
    outcome := outcome || jsonb_build_object('c', 'Exactly one real user is marked administrator', 'ok', hits = 1);

    delete from public.esti_staff where email like 'selftest-%';
    delete from public.esti_project where id like 'esti-selftest%';
    delete from public.esti_project_history where esti_project_history.project like 'esti-selftest%';
    delete from public.esti_exchange where party like 'selftest-%';

    insert into esti_result
        select ordinality, value ->> 'c', case when (value ->> 'ok')::boolean then 'PASS' else 'FAIL' end
        from jsonb_array_elements(outcome) with ordinality;
end
$test$;

select n, check_name, result from esti_result order by n;
