# Threat model

ARTO is an offline Windows desktop application with no online account, cloud service or telemetry. Threats come from files the user opens or imports, from the local machine and, when an administrator turns on sharing, from other devices on the office network.

## Assets

- **Project workbooks (`.esti`):** estimates, measurements, agreements, RA bills, party details and embedded logos and drawings.
- **Office directory and preferences:** `office.json`, logos and `preferences.sqlite` in the data folder.
- **Rate versions:** custom SOR rate versions under `RateCards`.
- **Company users and sharing:** salted password hashes in `company.db` and the server's private key in `server-certificate.dat`.
- **Company signing key and trusted senders:** `signing-key.dat` and `trusted-signers.json` in the company folder.
- **Exported reports:** Excel, PDF, CSV and JSON outputs.

## Trust boundaries and entry points

| Entry point | Source | Controls |
| --- | --- | --- |
| Open workbook | Any `.esti` file | Application ID and schema version checks, `quick_check`, parameterised SQL, checked JSON payloads, backup before upgrade |
| Company files (`.estitender`, `.estibid`, `.estiwork`, `.estibill`) | Another company | Signature checked before the content is read; a changed file is refused; a new sender is confirmed by fingerprint; unsigned files need consent and are marked; 16 MiB limit. A bid is also encrypted for the office that exported the tender (AES-256-GCM, key agreed with ECDH) |
| Project package (`.estipkg`) | Shared file | 512 MiB limit, exactly two fixed entries (no path traversal), manifest size cap, SHA-256 check, identity check |
| Resource package (`.estires`) | Shared file | 16 MiB limit, envelope hash, at most 10,000 validated records |
| SOR CSV import, rate CSV review | Shared file | 32 MiB and 8 MiB limits, strict headers, per-row validation |
| Drawings (PDF, DXF) | Shared file | 32 MiB, PDF signature check, DXF group and geometry limits |
| Company and contractor logos | Local image | PNG or JPEG extension, 2 MiB, copied under a generated name; stored names validated against traversal |
| Office server (TCP 47510) | Devices on the network | Off until started; needs company users; TLS; one request per connection; a file is read only after sign-in; message and file size limits; 16 connections; slower after five failed sign-ins from one address |
| Site records from the ARTO phone app | Signed-in estimator | Same server, sign-in and TLS; at most 5,000 records and 1 MiB each; a record is changed only from the revision the phone last saw; a bill already taken is locked; nothing enters a project file until someone in the office takes it |
| Returned project | Signed-in estimator | Must open as the same project; replaces the server copy only if unchanged since take-out; earlier copy kept; new names checked against path traversal |
| Office server reply | The server a client confirmed | Certificate fingerprint pinned before the password is sent; project names checked before use as file names |
| Exports | Written by ARTO | Temporary file then atomic move; spreadsheet text stored as text (no formulas); CSV cells prefixed against formula injection |
| Opening an exported file | User action | Opens only the path the user just saved, with the default app |

## Threats and mitigations

| Threat (STRIDE) | Example | Mitigation | Residual risk |
| --- | --- | --- | --- |
| Tampering | Crafted workbook with malformed JSON or SQL objects | Checked schema, payload validation, transactions | Low |
| Tampering | Zip slip in project packages | Fixed entry names, no extraction of arbitrary paths | Low |
| Denial of service | Oversized or deeply nested inputs | Size limits on every import; expression nesting limit (64) in the calculator | Low |
| Information disclosure | Logs leaking account names or data | Log records operations, timings and errors only; user profile path masked; local only | Low |
| Information disclosure | Formula injection in exported spreadsheets | Text stays text in Excel; CSV prefixes `= + - @` | Low |
| Elevation of privilege | — | Runs as the user; no service or elevation | Not applicable |
| Repudiation | Changing an approved estimate or final bill | Approved revisions and final bills are immutable snapshots with approver or certifier and time | Low; approver names are typed text, not verified identities |

## Remaining network risks

- Every signed-in user can read a project until an administrator limits it under **Network sharing, Project access**. New projects, and copies saved as a new project, start open to everyone. The limit applies on the office server only.
- Every signed-in user, including a viewer, can receive the company profile, all clients, all contractors, all contractor rate lists and the mapped items, mapper groups and chains, and the PC keeps them after disconnecting. Limiting a project does not limit these.
- A connection has 20 seconds to sign in and one address may hold four, but five or more devices acting together could still fill the 16 places and keep others out.
- A signed-in user can send files up to 512 MB, held in memory. At most three move at once, so slow transfers can make others wait.
- The activity log records sign-ins and what was done with each project, but it is an ordinary file: someone who can change the company folder can change it. It is kept without a limit. If an entry cannot be written, the action still goes ahead and the diagnostic log says so.
- An estimator's phone can read the agreed rates of every project its user may reach and send records to it. Remove or change the user if a phone is lost.
- Server and signing keys are protected for one Windows user. Another program run by that user can still open them.
- A signature can be removed to pass a changed file as unsigned; the receiver is warned but may accept it. A sender is only as certain as the fingerprint check made with them.
- A bid is encrypted only when the tender file was signed; a bidder who is sent an unsigned or forged tender and accepts it can reveal rates. The bidder name and signature stay readable. The bid and the tender's rates are not encrypted inside either company's project files.
- The port is meant for a private network. It has not been reviewed for exposure to the internet.

## Out of scope

- **Encryption at rest:** project files rely on Windows file permissions and, where configured, BitLocker.
- **Protection from the PC's own Windows users:** sign-in controls ARTO's commands, not the files.
