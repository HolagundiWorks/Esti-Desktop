# Threat model

ESTI is a single-user, offline Windows desktop application. It has no server, account, network listener or telemetry. The relevant threats come from files the user opens or imports, and from the local machine.

## Assets

- **Project workbooks (`.esti`):** estimates, measurements, agreements, RA bills, party details and embedded logos and drawings.
- **Office directory and preferences:** `office.json`, logos and `preferences.sqlite` in the data folder.
- **Rate versions:** custom SOR rate versions under `RateCards`.
- **Exported reports:** Excel, PDF, CSV and JSON outputs.

## Trust boundaries and entry points

| Entry point | Source | Controls |
| --- | --- | --- |
| Open workbook | Any `.esti` file | Application ID and schema version checks, `quick_check`, parameterised SQL, checked JSON payloads (ER-08), backup before upgrade |
| Project package (`.estipkg`) | Shared file | 512 MiB limit, exactly two fixed entries (no path traversal), manifest size cap, SHA-256 check, identity check |
| Resource package (`.estires`) | Shared file | 16 MiB limit, envelope hash, at most 10,000 validated records |
| SOR CSV import, rate CSV review | Shared file | 32 MiB and 8 MiB limits, strict headers, per-row validation |
| Drawings (PDF, DXF) | Shared file | 32 MiB, PDF signature check, DXF group and geometry limits |
| Company and contractor logos | Local image | PNG or JPEG extension, 2 MiB, copied under a generated name; stored names validated against traversal |
| Exports | Written by ESTI | Temporary file then atomic move; spreadsheet text stored as text (no formulas); CSV cells prefixed against formula injection |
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
| Repudiation | Changing an approved estimate or final bill | Approved revisions and final bills are immutable snapshots with approver or certifier and time | Low; names are not authenticated identities (single-user app) |

## Out of scope

- **Authentication and access control:** ESTI is single-user and deliberately has no accounts.
- **Encryption at rest:** project files rely on Windows file permissions and, where configured, BitLocker.
- **Network threats:** ESTI makes no network calls at run time.
