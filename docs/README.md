# ARTO documentation

## Start here

| Document | Owns |
| --- | --- |
| [Roadmap](roadmap.md) | Implementation order, work slices, prerequisites, acceptance gates and current status |
| [Product and workflows](product.md) | Product boundaries, ownership, project lifecycle and end-to-end behavior |
| [Desktop UX](desktop-ux.md) | WinUI preview, WPF parity baseline, navigation and accessibility |
| [UI and UX guidelines](design/ui-ux-guidelines.md) | Shared design rules, tokens, sizes and UX for all desktop, phone and web apps |
| [Phone and web handover](design/phone-and-web-handover.md) | What the phone apps and their PC pages change to follow the guidelines |
| [Names](terminology.md) | One name for each thing in both apps, reports and guides |
| [Rebrand handover](rebrand-arto-cobit.md) | What was renamed to ARTO and COBIT, what keeps its earlier name, and what is left to connect |
| [Practitioner workflows](research/practitioner-workflows-2026.md) | Research, proposed workflow redesign and feature backlog (proposal) |
| [Interior finishing rates](research/interior-finishing-rates.md) | Indicative Bengaluru rates, draft specifications and scope (not app data) |
| [WinUI accessibility audit](accessibility-audit.md) | WCAG 2.2 AA findings, Appearance settings and verification scope |
| [Enterprise readiness audit](enterprise-readiness/ENTERPRISE_READINESS_AUDIT.md) | Hardening findings, measured performance, test evidence and outstanding release gates |
| [Resources and SOR](resources-sor.md) | Catalogues, versioning, rights, import, search, pinning and resource updates |
| [Estimation and reporting](estimation.md) | Item register, measurement input, units, formulas, rates, totals, BOQ, approvals and exports |
| [CPWD-oriented workflow specification](cpwd-workflow.md) | Planned project and party records, detailed estimates, MB, rate analysis, reconciliation and contractor bills |
| [Drawing takeoff and relationships](takeoff-relationships.md) | Drawing versions, calibration, geometry evidence, generated quantities and graph behavior |
| [CAD takeoff companion](cad-kit-takeoff-plan.md) | CAD grids, member and opening marks, room finishes, RCC quantities and ARTO packaging |
| [Architecture](architecture.md) | Module boundaries, persistence ownership, commands, dependency choices and diagnostics |
| [Element-first architecture brief](../ESTI_Developer_Architecture.md) | Proposed workflow and phase exit gates |
| [Repository structure](REPOSITORY_STRUCTURE.md) | Layout, source ownership, relocations and cleanup evidence |
| [Component catalogue](architecture/component-catalogue.md) | Internal engines, adapters, contracts and test coverage |
| [Technology stack](architecture/technology-stack.md) | Frameworks, tooling and dependency sources |
| [Workbook format](workbook-format.md) | Shipped schema, file compatibility, migrations, backups and future logical model |
| [Developer practices](development-practices.md) | Do’s and don’ts, onboarding and change workflow |
| [Agent rules](../AGENTS.md) | Repository-wide instructions for development agents |
| [Verification and release](quality-release.md) | Test matrix, benchmark workloads, build and packaging gates |
| [Full-system qualification](testing/FINAL_RELEASE_QUALIFICATION.md) | Beta.9 AutoCAD comparisons, release evidence and remaining acceptance checks |
| [BIM estimating workflow case study](testing/bim-estimating-workflow-case-study.md) | Research basis and synthetic tests for scope, mapping and measurement readiness |
| [Decision register](decisions/README.md) | Accepted baselines and open choices with their required evidence |
| [Using the current app](user/manual.md) | Workflows available in the current build, including ARTO Admin and network sharing |
| [COBIT guide](user/builder.md) | The contractor's edition |
| [Threat model](enterprise-readiness/THREAT_MODEL.md) | What is protected, entry points, the office network and remaining risks |
| [Quick start](user/quick-start.md) | Start a project and produce an estimate |
| [Keyboard shortcuts](user/keyboard-shortcuts.md) | The keys the Windows apps use |
| [Installation and distribution](user/installation.md) | Install, repair, upgrade, portable mode and rollback |
| [Backup and recovery](user/backup-and-recovery.md) | Checkpoints, manual backups and workbook recovery |
| [Troubleshooting](user/troubleshooting.md) | Common faults and recovery actions |
| [Support policy](../SUPPORT.md) | Reporting, sharing diagnostics and support scope |
| [Product readiness audit](release/product-readiness-audit.md) | Packaging gaps, implementation priorities and approvals |
| [Release engineering](release/build-and-release.md) | Versioning, channels, signatures and artifact checks |
| [Licensing architecture](LICENSING_ARCHITECTURE.md) | Open-source compliance and package inventory |
| [Branding guidelines](design/branding.md) | Marks, icons, templates and typography |
| [Third-party notices](../THIRD-PARTY-NOTICES.md) | Licenses, font provenance and the dependency inventory entry point |

## Historical references

These source documents preserve earlier requirements and proposals. Use the roadmap, decision register and verification evidence for the current implementation.

| Source | Role |
| --- | --- |
| [Complete Developer Handbook v2.0](reference/ESTI-Complete-Developer-Handbook.md) | Consolidated proposal and detailed release target. Its phase ordering informs the maintained roadmap. |
| [Earlier functional specification](reference/01-FUNCTIONAL-SPECIFICATION.md) | Product rationale, workflow detail and examples |
| [Earlier master developer guidelines](reference/ESTI-Master-Developer-Guidelines.md) | Technical baseline and earlier phase plan |

| Handbook section | Maintained home |
| --- | --- |
| 1, 2, 4 and 20 | [Product and workflows](product.md) and [Roadmap](roadmap.md) |
| 3 and accessibility from 15 | [Desktop UX](desktop-ux.md) |
| 5 | [Resources and SOR](resources-sor.md) |
| 6, 7 and 10–12 | [SOR CSV import](resources-sor.md#custom-sor-csv-import) and [Estimation and reporting](estimation.md) |
| 8 and 9 | [Drawing takeoff and relationships](takeoff-relationships.md) |
| 13 | [Workbook format](workbook-format.md) and [Architecture](architecture.md) |
| 14 and reliability from 15 | [Architecture](architecture.md) and [Developer practices](development-practices.md) |
| 16–18 | [Roadmap](roadmap.md), [Verification and release](quality-release.md), [Agent rules](../AGENTS.md) and [Third-party notices](../THIRD-PARTY-NOTICES.md) |
| 19 | [Decision register](decisions/README.md) |
