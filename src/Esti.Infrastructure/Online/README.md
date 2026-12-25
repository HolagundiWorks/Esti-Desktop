# Online site sync

`site-sync.sql` is the database side of the optional sync between ARTO on the phone and the office when they are apart ([ADR 0048](../../../docs/decisions/0048-online-site-sync.md)). Each office runs it in its own Supabase project. ARTO Admin uses it on its Online sync page; the phone app does not yet. It has run only on a local PostgreSQL 16, not on Supabase.

## Set up an office, from an empty account

1. Create a Supabase account in the office's name, turn on two-step sign-in for it, and create a project in the region nearest the office (Mumbai in India). Keep the database password in the office; ARTO never asks for it.
2. Under Authentication, turn off new user sign-ups. Add one user for the office and one for each person who will sync, each with their own email and password.
3. Paste `site-sync.sql` into the SQL editor and run it. Running a later version again keeps the records.
4. Run this in the SQL editor with the office user's email: `select arto.make_office('office@example.com', 'Office');`
5. To check it, paste and run `tests/SiteSync/check-site-sync.sql`. Every line should say ok. It takes back what it did.
6. Copy the project's address and its publishable key. In ARTO Admin, open **Administration, Online sync** and enter them with the office user's email and password. Then add the people and put projects online there. Never give anyone the secret key.

A free project pauses after about a week with little use and has no automatic backups. Use a paid plan before relying on it for bills.

Whoever can open the Supabase project can read every record, agreed rate and bill in it.

## What the apps call

Signed in as a Supabase user, through `rest/v1/rpc/`. Records have the form they have on the office Wi-Fi.

| Function | Who | What it does |
| --- | --- | --- |
| `arto_me()` | Everyone added | Their name, and whether they are the office. |
| `arto_projects()` | Everyone added | The projects they reach, with agreements. |
| `arto_sync(request)` | Everyone added | Takes `{"Since", "Records"}`, gives `{"Since", "Store", "Records"}`. The office adds `"For"`, a person's name, to pass on what reached it over Wi-Fi. |
| `arto_office_save(request)` | Office | Statuses, replies, locks and deletions, as `{"Records"}`. The content stays as the site wrote it. |
| `arto_office_publish(content, people)` | Office | Publishes a project and gives it to exactly the people named. |
| `arto_office_withdraw(project_id)` | Office | Takes a project offline and keeps its records. |
| `arto_office_person(email, name)`, `arto_office_remove_person(name)`, `arto_office_people()` | Office | Who takes part. |

Each person can listen to one private Broadcast topic, `arto:` and their user id. It says `changed` and nothing else; the app then calls `arto_sync`.

What an app has to do:

- Send the `Revision` it last received for a record, or 0 if it never received one. Conflicts are settled by what the sender had seen.
- Send as `Changed` the time of the edit. The phone sends the time of the sync today, so of two phones the last to sync would win.
- Count a record as sent only if it comes back with the same `Payload`.
- If `Store` is not the one it knows, forget what was exchanged and send everything again. After restoring a database backup, run `update arto.counter set store = gen_random_uuid();`.

## Run the checks locally

On an empty PostgreSQL database, never on Supabase for the first file:

```sh
createdb arto
psql -v ON_ERROR_STOP=1 -d arto -f tests/SiteSync/local-supabase.sql
psql -v ON_ERROR_STOP=1 -d arto -f src/Esti.Infrastructure/Online/site-sync.sql
psql -d arto -f tests/SiteSync/check-site-sync.sql
```
