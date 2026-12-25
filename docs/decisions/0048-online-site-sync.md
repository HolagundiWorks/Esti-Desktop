# ADR 0048: Online site sync through Supabase

Status: direction decided by the owner, December 2026; amends ADR 0040, which dropped every cloud service. Built: the database script, and the office side in ARTO Admin. Not built: the phone side and the live signal.

## Context

ARTO on the phone exchanges site records and measured bills with the office over the office Wi-Fi. Away from the office nothing moves until the phone is back.

## Decision

- An office may switch on a sync through a Supabase project of its own. Each office has its own account; there is no shared one. Without it, everything works as before and nothing leaves the office network.
- Only site records, and the projects with frozen agreements needed to measure bills, go online. Project files, estimates, users' ARTO passwords, photos and fees do not.
- With it on, the database holds the main copy and settles conflicting edits, so phones sync while the office PC is off. The office Wi-Fi is then the fallback, and ARTO Admin passes on what it receives there. An office without it keeps settling records itself.
- A record is settled in three parts by comparing with what the sender had last seen: the site's content, the status and the reply. A part changed by one side is kept; where both changed it, the later stands. The state that gave way is kept. A deletion on site stands. A bill the office has taken is locked.
- ARTO Admin does the office's part while it is open, every 20 seconds. `site.sqlite` stays a full copy that ARTO reads and answers as before. Changes made there, or received over Wi-Fi, wait in it in order until the database has settled them. One the database refuses is set aside and shown, and does not hold back the rest.
- The office chooses which projects go online and for whom. Someone removed in the office, or kept out of a project there, loses it online at the next sync.
- The sign-in is kept as a session token that only this Windows user can open. The password is not kept, and the token is not in the company backup.
- Applications call a few functions as a signed-in user with the publishable key. Tables are not served. The secret key is never used, and no address or key is committed.

## Consequences

- Whoever can open the office's Supabase project can read its records, agreed rates and bills.
- The conflict rules exist twice, in the database and in the office server, and the office server still settles whole records.
- The office depends on Supabase's backups and terms. ARTO Admin keeps a full local copy and sends it again if the database is restored or replaced.
- A bill can change online just before the office's lock on it arrives. The lock is then refused, and the office discards the draft RA bill and takes the bill again.
- Setup needs a person who can make an account and run a script.

## Verification

`tests/SiteSync/check-site-sync.sql` holds 62 checks of access, conflicts, bills and signals. They pass on a local PostgreSQL 16 with stand-ins for Supabase's own parts, also when run without superuser rights. With eight connections changing records at once, a ninth reading along missed no change. `OnlineOfficeTests` covers the office side against a stand-in. The same code was also run against the script on that local database, with both sides changing records at once, and both copies ended the same. None of it has run on a Supabase project.
