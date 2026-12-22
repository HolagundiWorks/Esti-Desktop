# ADR 0040: Connector app and storage modes

Status: proposed, December 2026. Once accepted it supersedes ADR 0035 and ADR 0039. Nothing here is built yet.

## Context

Sign-in, roles and cloud features inside ESTI and ESTI-Builder made setup and daily use complicated. Security and storage
should be set up once, in one place, for every ESTI application.

## Decision

### One Connector application

- It serves ESTI, ESTI-Builder and later ESTI applications.
- It creates companies and holds the company profile, engineers, users and roles.
- Opening the Connector always requires sign-in.
- ESTI applications run without a sign-in and use the role of the person signed in to the Connector. Each may have an
  optional lock password.
- Without the Connector, every ESTI application works fully, locally and without restrictions.

### Storage, chosen for each company

| Mode | Working files | Cloud | Without internet |
| --- | --- | --- | --- |
| Local (default) | On the PC | Nothing | Works |
| Mirrored | On the PC | One-way encrypted copy, to restore from | Works; the copy catches up later |

### Exchange, a separate switch in either mode

Sends and receives only the files passed between applications: tenders, bids, bills and additional work.

### Cloud-only storage is left out

A project is a database file that must be on the PC to be opened, so "cloud-only" would mean downloading and uploading it
around every session, and no work without internet. Several PCs editing the same files needs its own decision.

### Encryption

- The mirror is encrypted on the PC before upload, with a company recovery passphrase. The cloud provider cannot read it.
  If the passphrase is lost, the copy cannot be read; the files on the PC are unaffected.
- Files on the PC are not encrypted by ESTI; use Windows disk encryption. Sign-in and lock passwords control access only.
- Exchanged files are protected by the database's access rules.

## Consequences

The sign-in and Connector pages leave ESTI and ESTI-Builder, as do online project check-out and company record sync. A
mirror is not a way for two PCs to work on the same company at once.
