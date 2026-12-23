# ADR 0040: Esti Admin

Status: accepted, December 2026; supersedes ADR 0035 and ADR 0039. Built: the Esti Admin application with company profile, users
and company backup; network sharing and project check-out while Esti Admin is open; signed files. Not built: the Windows service, scheduled
backup and encryption of bids.

## Context

Sign-in, roles and cloud features inside ESTI and ESTI-Builder made setup and daily use complicated. Company data should be
managed in one place, on the office's own computers, with no cloud service.

## Decision

### One administration application

- **Esti Admin** is installed on the office's main PC. It manages the database, company profile, users and roles.
- A Windows service is to serve the office network, so other PCs stay connected while the Admin window is closed. Until it is
  built, sharing works while Esti Admin is open.
- ESTI and ESTI-Builder connect with the PC name or IP address, port and their user credentials, over encrypted traffic.
- One person edits a project at a time; others open it read-only. A project can be taken out to work away from the office.
- The service backs up daily to a second drive.
- The company profile, users, clients and contractors are changed only in Esti Admin; contractor rate lists stay in ESTI. ESTI works without it, but those cannot be entered there.
- Supabase and every other cloud service are dropped.

### The network protocol

- TCP, port 47510 unless changed, inside TLS from .NET. No added packages and no HTTP server.
- The server makes its own certificate, kept in the company folder as `server-certificate.dat`, protected with Windows data
  protection (DPAPI) for the user who runs the server. An earlier `server-certificate.pfx` is converted with the same
  fingerprint and removed. The Windows service will need the key protected for its own account. A client confirms the certificate's fingerprint once and sends no password to any other.
- One request for each connection: a JSON message, optionally followed by a project file. Sign-in returns a token, kept in
  memory on both sides; removing a user or changing a password ends it.
- A returned project must be the same project, and replaces the server's copy only if that copy is unchanged since it was
  taken out. The earlier copy is kept.
- The company backup leaves out the certificate, so a restored server is confirmed again by each client.

### Signed files between companies

`.estitender` (tender), `.estibid` (submitted bid), `.estiwork` (additional work) and `.estibill` (running bill, new).

- Each company has its own signing key. The receiving application checks the signature and, the first time, asks the user to
  confirm the sender's fingerprint with them.
- A bid records the tender revision it answers and is encrypted for the office that issued the tender.
- ESTI-Builder can hold its company's key without Esti Admin.
- The key is ECDSA P-256, kept as `signing-key.dat` in the company folder, protected with DPAPI for the Windows user and
  left out of backups. Confirmed senders are listed in `trusted-signers.json`.
- A signed file is a JSON envelope (`esti-signed-1`) holding the file's content, the signer's name and public key, and a
  signature over name and content. A file without it is read as unsigned, after the user agrees. Earlier versions cannot
  open signed files.
- A received running bill is shown, not stored.
- Not built: encrypting a bid for the issuing office. A bid file is signed and readable by anyone who holds it.
- This is not a digital signature under the IT Act.

### Later: a server version

The same service, installable on a hosted server. It remains ESTI's own server, not a general database service. The first
version keeps the network boundary (an authenticated, encrypted API, no file shares) and storage behind it replaceable, so
that hosting does not change the applications.

## Consequences

The sign-in pages leave ESTI and ESTI-Builder when Esti Admin replaces them. The Connector pages and Supabase code are
already removed. The Android site app is dropped.
