# ADR 0045: Site records and running bills from ARTO on the phone

Status: accepted, December 2026. The office network route is built; the Supabase route is not.
Supersedes two points of [ADR 0040](0040-connector-app-and-storage-modes.md): that the Android site app is dropped, and
that Supabase is ruled out altogether.

## Context

ARTO on the phone is the architect's site app. Snags, queries, daily logs and running bills start on site; estimates and final
bills belong in ARTO on the desktop. The owner asked for both to exchange records in both directions, on the office Wi-Fi or in real
time through Supabase.

## Decision

- The phone signs in to ARTO Admin's office server with a company user of Estimator role or higher, over the same
  fingerprint-pinned TLS connection. No new server or port is added.
- Three requests are added: list projects with their agreements and billed quantities, exchange site records, and save
  one record from the desktop.
- Site records are kept in `site.sqlite` in the company folder, not in the project file. A phone can send while an
  estimator has the project taken out, and the project file schema does not change.
- Each record has a revision. A change based on an older revision is not written over a newer one, whatever the clocks
  say. The phone gets the newer one back in the same reply, joins its change to it and sends it again. Only a deletion
  gives way to a change that had not seen it. What did not stand is kept in the `superseded` table.
- A running bill from site changes no project by itself. An estimator takes it, which creates a draft RA bill priced at
  the frozen agreement. The site record is then locked. Only the desktop certifies a final bill.
- Photos and fees are not sent: the desktop does not store site photos, and fees are the architect's own.
- The desktop stays complete without a phone, an account or a network.

## Supabase

It is a second, optional route for the same records with the same revisions, for use away from the office. It needs
the owner's choice of project and permission to create its table and users, with row-level security, before it is
built. The office network route does not depend on it.

## Consequences

- `site.sqlite` is part of the company backup.
- An estimator's phone can read the agreed rates of every project its user may reach. A project limited to other users is
  neither listed nor exchanged.
- The phone syncs only while it is open and on Wi-Fi.

## Verification

`SiteRecordTests` and `OfficeNetworkTests` cover the exchange, stale and locked records, roles and taking a bill once.
The roadmap's evidence table records the check on a phone.
