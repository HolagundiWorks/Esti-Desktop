# ADR 0040: Esti Admin

Status: accepted, December 2026; supersedes ADR 0035 and ADR 0039. Built: the Esti Admin application with company profile, users
and company backup, on the same PC as ESTI. Not built: the network service, project check-out, automatic backup and signed files.

## Context

Sign-in, roles and cloud features inside ESTI and ESTI-Builder made setup and daily use complicated. Company data should be
managed in one place, on the office's own computers, with no cloud service.

## Decision

### One administration application

- **Esti Admin** is installed on the office's main PC. It manages the database, company profile, users and roles.
- A Windows service serves the office network, so other PCs stay connected while the Admin window is closed.
- ESTI and ESTI-Builder connect with the PC name or IP address, port and their user credentials, over encrypted traffic.
- One person edits a project at a time; others open it read-only. A project can be taken out to work away from the office.
- The service backs up daily to a second drive.
- The company profile, users, clients and contractors are changed only in Esti Admin; contractor rate lists stay in ESTI. ESTI works without it, but those cannot be entered there.
- Supabase and every other cloud service are dropped.

### Signed files between companies

`.estitender` (tender), `.estibid` (submitted bid), `.estiwork` (additional work) and `.estibill` (running bill, new).

- Each company has its own signing key. The receiving application checks the signature and, the first time, asks the user to
  confirm the sender's fingerprint with them.
- A bid records the tender revision it answers and is encrypted for the office that issued the tender.
- ESTI-Builder can hold its company's key without Esti Admin.
- This is not a digital signature under the IT Act.

### Later: a server version

The same service, installable on a hosted server. It remains ESTI's own server, not a general database service. The first
version keeps the network boundary (an authenticated, encrypted API, no file shares) and storage behind it replaceable, so
that hosting does not change the applications.

## Consequences

The sign-in pages leave ESTI and ESTI-Builder when Esti Admin replaces them. The Connector pages and Supabase code are
already removed. The Android site app is dropped.
