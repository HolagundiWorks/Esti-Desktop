# ADR 0040: Esti Admin

> The separate application is replaced by [ADR 0048](0048-one-arto-app.md): administration is part of ARTO. The rest stands.

Status: accepted, December 2026; supersedes ADR 0035 and ADR 0039. Built: the Esti Admin application with company profile, users
and company backup, restore and a daily backup while it is open; network sharing and project check-out while Esti Admin is open; signed files and encrypted bids. Not built: the Windows service.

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
- Supabase and every other cloud service are dropped. ([ADR 0045](0045-site-records-from-arto.md) reopens Supabase as an optional second route for site records.)

### The network protocol

- TCP, port 47510 unless changed, inside TLS from .NET. No added packages and no HTTP server.
- The server makes its own certificate, kept in the company folder as `server-certificate.dat`, protected with Windows data
  protection (DPAPI) for the user who runs the server. An earlier `server-certificate.pfx` is converted with the same
  fingerprint and removed. The Windows service will need the key protected for its own account. A client confirms the certificate's fingerprint once and sends no password to any other.
- One request for each connection: a JSON message, optionally followed by a project file. Sign-in returns a token, kept in
  memory on both sides; removing a user or changing a password ends it.
- A returned project must be the same project, and replaces the server's copy only if that copy is unchanged since it was
  taken out. The earlier copy is kept.
- Project access is a list of user names for each project identity, kept in `project-access.json`. No entry means everyone who
  signs in; administrators are never limited. A damaged file refuses everyone else rather than opening projects.
- What users do is added to `office-log.sqlite`. A failed sign-in is recorded without the typed name, which may be a password.
- Company records go one way, from the server to PCs that choose to follow it. A PC asks with the hash of what it holds and
  receives all of them when they differ. It then refuses local changes, so there is nothing to merge. Contractor rate lists are
  the exception: ESTI publishes them, so a following PC sends a new version to the server, which refuses it if another came first.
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
- A bid is encrypted so that only the office that exported the tender can open it; the bidder's copy stays in their project.
  - That office has a second key pair, ECDH P-256, kept as `bid-key.dat` and protected like the signing key, so that one key
    does not both sign and decrypt. Each signed tender carries its public half (`BidKey`). A key in an unsigned tender, or in
    the tender copy inside a bid, is ignored.
  - Each bid uses a new ephemeral key, HKDF-SHA256 and AES-256-GCM, from .NET with no added package. The encrypted content is
    then signed by the bidder. The bidder's signing key is bound into the encryption, so another company cannot sign the
    ciphertext as its own.
  - A lost key, another PC or another Windows user cannot open earlier bids, and there is no recovery. The office exports the
    tender again and bidders submit again. A bidder who opens a changed copy signed by a different sender is asked before
    the key in their project changes.
  - A bid on a tender without a key (unsigned, or from an earlier version) is written unencrypted and both sides are told.
    Earlier versions cannot open an encrypted bid.
- This is not a digital signature under the IT Act.

### Later: a server version

The same service, installable on a hosted server. It remains ESTI's own server, not a general database service. The first
version keeps the network boundary (an authenticated, encrypted API, no file shares) and storage behind it replaceable, so
that hosting does not change the applications.

## Consequences

The sign-in pages leave ESTI and ESTI-Builder when Esti Admin replaces them. The Connector pages and Supabase code are
already removed. The Android site app is dropped; [ADR 0045](0045-site-records-from-arto.md) replaces that
point with the separate ARTO app.
