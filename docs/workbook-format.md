# ARTO workbook format

## Current schema

A workbook is a SQLite database with extension `.esti` and application ID `0x45535449`. The current schema version is `10`. The creation transaction initializes the schema and inserts one project. The `project` table holds the project ID, number, name, location, client and edit version. The `estimate` table holds one record per estimate with its project ID foreign key, name, type, purpose and edit version. IDs are UUIDs stored as text. Edit versions reject writes from stale editors.

| Table | Keys and constraints |
| --- | --- |
| `project` | Singleton integer key constrained to 1. Unique text ID. Name required, with nonempty trimmed value. Number, location and client are required text fields that can be empty. Integer edit version starts at 1. |
| `estimate` | Text ID primary key, indexed `project_id` foreign key, nonempty trimmed name, purpose text and integer edit version starting at 1. Integer estimate type is 1–9 in the order defined by [EstimateType](../src/Esti.Domain/Estimate.cs). |

The `resource_snapshot` table stores each pinned definition, its catalogue metadata and provenance under a composite ID/version key. All three tables are strict. SQLite connections enable foreign keys. The application uses separate connections per operation and compares IDs and edit versions for writes. See [the SQLite implementation](../src/Esti.Infrastructure/SqliteProjectWorkbook.cs) for the executable schema.

The project profile JSON can contain optional client, contractor and preparing-office (`CompanyDirectoryDetails`) directory snapshots. Each holds the address, contact person, email, phone, directory reference and registration where available. Contractor and office snapshots can also hold the legal name, branch, designation, website, GSTIN, PAN, registration class, registering authority, registration validity date (ISO `yyyy-MM-dd`) and the logo embedded as base64 PNG or JPEG data (`LogoData`, `LogoFormat`), so a moved project keeps it. `PreparedByDetails` and `CheckedByDetails` hold the engineers' name, designation, discipline, registration and credentials copied from Company settings. The profile keeps `Designation` and `Registration` as single-line versions of the preparer's details for reports and the WPF app. `SanctionReference` and `RateBasis` are no longer edited, but existing values are kept. Client address and contact also populate the existing profile fields used by reports and the WPF app. Older profiles open with empty snapshot fields, and adding these optional JSON properties needs no SQLite migration.

The schema 8 agreement payload can also carry a project-local contractor code and a list of prior frozen revisions. Schema 9 adds `ra_bill`: each row stores a running account bill as JSON with its contractor, number, agreement version, bill date, measured items and, once final, the priced lines, certifier and time. An estimate's draft pricing policy can carry an optional `RateVersion`. See [ADR 0010](decisions/0010-running-account-bills.md). Schema 12 adds no table: the project profile gains the link to ARTO CAD's drawing database, the drawing standards and what was last agreed, which an earlier version would drop. See [ADR 0053](decisions/0053-project-exchange-file.md). Schema 11 adds `estimate_mapper`: the node graph of an estimate's quantity mapper as JSON, keyed by estimate ID with a version check; its quantities are stored in the draft's rows. See [ADR 0043](decisions/0043-quantity-mapper.md). A version 3 graph also holds the mapped items the estimate uses, each with its definition and dimension rows; see [ADR 0044](decisions/0044-mapped-items.md). Schema 10 adds `tender`: each row stores one tender with its bids and scoring as JSON, keyed by tender ID with a version check. See [ADR 0028](decisions/0028-offline-tendering.md). Starting or freezing an agreement revision updates its payload and optimistic revision in one transaction. Previously frozen schedules remain readable with their original version codes.

A tender package in the `tender` row can hold `BidKey`, the issuer's public key (base 64 SubjectPublicKeyInfo, ECDH P-256) from the signed tender file, for which a bid is encrypted. It is empty on the issuer's own record and on tenders without one; no schema change is needed, and a version that does not know the field drops it on save.

## Company files

`.estitender`, `.estibid`, `.estiwork` and `.estibill` are JSON, wrapped when signed in an `esti-signed-1` envelope (signer name, public key, base 64 content and signature). The content of an encrypted `.estibid` is binary instead of JSON: the ASCII marker `ESTIBID1`; the recipient public key and the ephemeral public key, each preceded by its length as a big-endian 32-bit integer; a 12-byte nonce; a 16-byte AES-GCM tag; and the ciphertext of the bid JSON. The key is HKDF-SHA256 of the ECDH secret, with the marker and both public keys as info; the associated data is the marker, the signer's public key text, and both public keys. An encrypted bid is valid only inside a signed envelope. See [ADR 0040](decisions/0040-connector-app-and-storage-modes.md).

## Compatibility and recovery

The optional `Specifications` field in the project profile stores selected work snapshots with source IDs, descriptions, units, categories and provenance. New catalogue selections can include a work definition snapshot. `SpecificationsFrozenAt` marks a frozen list. Both fields use the existing profile JSON and project edit version. A scoped estimate starts with ordinary draft items and resource pins saved together. Frozen agreement rates and published branded material pins keep their separate snapshots. [Project specification decision](decisions/0011-project-specifications-and-branded-materials.md)

Opening verifies the application ID and schema version and runs SQLite's quick integrity check. On writable open of schemas 1 through 9, ARTO creates a sibling `<name>.schema<version>.<id>.estibak` snapshot before adding required tables and columns and advancing the schema in one transaction. An upgrade requires write access to the workbook and its directory. If the backup fails, the upgrade does not start.

Manual backups use the SQLite backup API to copy the last committed project and estimate data. Restore creates an independent `.esti` file from a snapshot and preserves the original backup. The first writable open of a restored schema 1 file follows the normal upgrade flow.

| Schema | Contents | Current application behavior |
| --- | --- | --- |
| 1 | Project metadata only | Check format and integrity, save a sibling backup, add estimates and resource snapshots transactionally and reopen as version 9. |
| 2 | Project metadata and estimate records | Open read-only or back up and upgrade on writable open. |
| 3 | Project metadata, estimates and custom resource snapshots | Open read-only or back up and upgrade on writable open. |
| 4 | Snapshots also retain SOR code, currency, exact decimal rate and original rate/unit text | Open read-only or back up and upgrade on writable open. |
| 5 | Draft item registers and measurement inputs alongside all prior data | Open read-only or back up and upgrade on writable open. |
| 6 | Pricing policy, draft lineage, approved estimates and embedded drawing versions | Open read-only or back up and upgrade on writable open. |
| 7 | Structured project profile with client and preparing office details | Open read-only or back up and upgrade on writable open. |
| 8 | Project contractor and `agreement_schedule` snapshots with per-contractor revisions and unique frozen versions | Open read-only or back up and upgrade on writable open. |
| 9 | `ra_bill` running account bills per contractor, priced at a frozen agreement version, with one draft per contractor and immutable final bills | Open, edit drafts, freeze agreements, bill, back up and restore. |
| Later, unknown or unrelated | Outside the supported workbook contract | Reject before editing. |

Backups go to a temporary file in the destination directory before publishing to a new path. Restore uses the same SQLite snapshot mechanism. Prefer this workflow for open projects. If copying with the file manager, close the project and ensure pending SQLite journal state is complete before making a portable copy.

## Future logical schema

Schema 5 stores the working revision in `estimate_draft`, keyed by estimate ID with an optimistic version counter and versioned template references in its JSON payload. Writable upgrade initializes empty drafts for existing estimates. Older schemas remain readable. See [ADR 0005](decisions/0005-draft-measurements.md).

| Area | Planned entities and integrity boundaries |
| --- | --- |
| Project setup | Party and Location under a project. Location parents form an acyclic hierarchy. |
| Estimate scope | Revision under an estimate, with stable lineage and unique revision number within the estimate. WorkPackage, Chapter and EstimateItem are revision-scoped. |
| Measurements | MeasurementGroup, MeasurementRow, MeasurementInput, Variable, Expression and Template/RuleSnapshot. Each input field has a unique row/key pair and retains original text, unit and canonical value. |
| Resources and rates | ResourceSnapshot, SorCatalogue/SorItem, RateSnapshot, RateAnalysis and lines. Pin resource and rate versions and retain source, rights, unit and currency. |
| Evidence | DrawingDocument, DrawingRevision, Calibration, Takeoff and Attachment. Retain identity, hash, version, geometry and unit or scale provenance. |
| Relationships | Element, Graph, Node, Edge and GeneratedOutput. Enforce revision ownership and unique output identity per revision, graph, port, target and occurrence. |
| Calculations and issue | CalculationResult, Adjustment and AuditEvent. Preserve engine/policy version, result status, timestamp and significant lineage. |

The logical model expands through versioned migrations as features land. Validate same-revision ownership, use indexed foreign keys, and enforce approved immutability at the service and persistence boundaries. Version flexible JSON payloads and keep searchable relationships relational. Local preferences use a per-user SQLite database. Storage for resource libraries and attachments follows the [decision register](decisions/README.md).

Read-only inspection loads the project and estimates in one SQLite read transaction and skips upgrades. Schema 1 provides project details and an empty estimate list. See [ADR 0003](decisions/0003-workbook-access.md).

Schema 6 stores pricing inputs and linked evidence with the draft. Related tables hold the currency and rounding policy, current revision number, immutable approved snapshots indexed by estimate and revision, and drawing bytes indexed by drawing ID and number/revision. Workbook backups and duplicated projects preserve the exact issue data and drawing bytes.
