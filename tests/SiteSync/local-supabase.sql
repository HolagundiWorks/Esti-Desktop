-- Just enough of Supabase to run the site sync script and its checks on an empty PostgreSQL database. Never run it on Supabase.
create role anon nologin;
create role authenticated nologin;
create schema auth;
create table auth.users (id uuid primary key default gen_random_uuid(), email text);
create function auth.uid() returns uuid language sql stable as
    $f$ select (nullif(current_setting('request.jwt.claims', true), '')::jsonb ->> 'sub')::uuid $f$;
create schema realtime;
create table realtime.messages (id bigint generated always as identity, topic text, extension text, event text, payload jsonb, private boolean);
alter table realtime.messages enable row level security;
create function realtime.topic() returns text language sql stable as $f$ select nullif(current_setting('realtime.topic', true), '') $f$;
create function realtime.send(payload jsonb, event text, topic text, private boolean default true) returns void language sql as
    $f$ insert into realtime.messages (topic, extension, event, payload, private) values ($3, 'broadcast', $2, $1, $4) $f$;
grant usage on schema auth, realtime, public to anon, authenticated;
grant select, insert on realtime.messages to anon, authenticated;
-- As Supabase does, which the setup script has to undo.
alter default privileges in schema public grant execute on functions to anon, authenticated;
