# ADR 0045: Site records and running bills from ARTO

Status: accepted, December 2026. The office network route is built; the Supabase route is not.
Supersedes two points of [ADR 0040](0040-connector-app-and-storage-modes.md): that the Android site app is dropped, and
that Supabase is ruled out altogether.

## Context

ARTO is the architect's phone app. Snags, queries, daily logs and running bills start on site; estimates and final
bills belong in ESTI. The owner asked for both to exchange records in both directions, on the office Wi-Fi or in real
time through Supabase.

## Decision

- ARTO signs in to Esti Admin's office server with a company user of Estimator role or higher, over the same
  fingerprint-pinned TLS connection. No new server or port is added.
- Three requests are added: list projects with their agreements and billed quantities, exchange site records, and save
  one record from ESTI.
- Site records are kept in `site.sqlite` in the company folder, not in the project file. A phone can send while an
  estimator has the project taken out, and the project file schema does not change.
- Each record has a revision. A change based on an older revision is not written over a newer one.
- A running bill from site changes no project by itself. An estimator takes it, which creates a draft RA bill priced by
  ESTI at the frozen agreement. The site record is then locked. Only ESTI certifies a final bill.
- Photos and fees are not sent: ESTI does not store site photos, and fees are the architect's own.
- ESTI stays complete without ARTO, an account or a network.

## Supabase

It is a second, optional route for the same records with the same revisions, for use away from the office. It needs
the owner's choice of project and permission to create its table and users, with row-level security, before it is
built. The office network route does not depend on it.

## Consequences

- `site.sqlite` is part of the company backup.
- An estimator's phone can read the agreed rates of every project its user may reach. A project limited to other users is
  neither listed nor exchanged.
- ARTO syncs only while it is open and on Wi-Fi.

## Verification

`SiteRecordTests` and `OfficeNetworkTests` cover the exchange, stale and locked records, roles and taking a bill once.
The roadmap's evidence table records the check on a phone.
