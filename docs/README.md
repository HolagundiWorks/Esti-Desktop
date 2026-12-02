# ESTI documentation

## Start here

| Document | Owns |
| --- | --- |
| [Roadmap](roadmap.md) | Implementation order, work slices, prerequisites, acceptance gates and current status |
| [Product and workflows](product.md) | Product boundaries, ownership, project lifecycle and end-to-end behavior |
| [Desktop UX](desktop-ux.md) | WPF shell, screens, interactions, accessibility and component catalogue |
| [WinUI accessibility audit](accessibility-audit.md) | WCAG 2.2 AA findings, Appearance settings and verification scope |
| [Resources and SOR](resources-sor.md) | Catalogues, versioning, rights, import, search, pinning and resource updates |
| [SOR CSV import](sor-csv.md) | Supported format, column mapping, diagnostics, rate search and pinning |
| [Estimation and reporting](estimation.md) | Item register, measurement input, units, formulas, rates, totals, BOQ, approvals and exports |
| [CPWD-oriented workflow specification](cpwd-workflow.md) | Planned project and party records, detailed estimates, MB, rate analysis, reconciliation and contractor bills |
| [Drawing takeoff and relationships](takeoff-relationships.md) | Drawing versions, calibration, geometry evidence, generated quantities and graph behavior |
| [Architecture](architecture.md) | Module boundaries, persistence ownership, commands, dependency choices and diagnostics |
| [Workbook format](workbook-format.md) | Shipped schema, file compatibility, migrations, backups and future logical model |
| [Developer practices](development-practices.md) | Do’s and don’ts, onboarding and change workflow |
| [Agent rules](../AGENTS.md) | Repository-wide instructions for development agents |
| [Verification and release](quality-release.md) | Test matrix, benchmark workloads, build and packaging gates |
| [Decision register](decisions/README.md) | Accepted baselines and open choices with their required evidence |
| [Using the current app](user-guide.md) | Workflows available in the current build |
| [Third-party notices](../THIRD-PARTY-NOTICES.md) | Licenses, font provenance and the dependency inventory entry point |

## Source documents

The maintained documents above organize the specification by responsibility. Use the roadmap for sequencing and the decision register to determine which proposals can guide implementation. Use the code, workbook documentation and verification evidence to establish what is available today.

| Source | Role |
| --- | --- |
| [Complete Developer Handbook v2.0](reference/ESTI-Complete-Developer-Handbook.md) | Consolidated proposal and detailed release target. Its phase ordering informs the maintained roadmap. |
| [Earlier functional specification](01-FUNCTIONAL-SPECIFICATION.md) | Product rationale, workflow detail and examples |
| [Earlier master developer guidelines](ESTI-Master-Developer-Guidelines.md) | Technical baseline and earlier phase plan |

| Handbook section | Maintained home |
| --- | --- |
| 1, 2, 4 and 20 | [Product and workflows](product.md) and [Roadmap](roadmap.md) |
| 3 and accessibility from 15 | [Desktop UX](desktop-ux.md) |
| 5 | [Resources and SOR](resources-sor.md) |
| 6, 7 and 10–12 | [SOR CSV import](sor-csv.md) | Supported format, column mapping, diagnostics, rate search and pinning |
| [Estimation and reporting](estimation.md) |
| 8 and 9 | [Drawing takeoff and relationships](takeoff-relationships.md) |
| 13 | [Workbook format](workbook-format.md) and [Architecture](architecture.md) |
| 14 and reliability from 15 | [Architecture](architecture.md) and [Developer practices](development-practices.md) |
| 16–18 | [Roadmap](roadmap.md), [Verification and release](quality-release.md), [Agent rules](../AGENTS.md) and [Third-party notices](../THIRD-PARTY-NOTICES.md) |
| 19 | [Decision register](decisions/README.md) |
