# ESTI development instructions

## Start here

1. Read [the documentation index](docs/README.md), [roadmap](docs/roadmap.md) and [decision register](docs/decisions/README.md).
2. Read the handbook sections and maintained documents linked by the selected roadmap item. Inspect the relevant code, tests, local instructions and working tree before editing.
3. Follow the user's requested scope. For a general request to continue, take the first unblocked roadmap item. Deliver a testable slice through its normal application entry point and update the item's evidence.

## Repository rules

- Use the [repository structure](docs/REPOSITORY_STRUCTURE.md) for file placement and the [component catalogue](docs/architecture/component-catalogue.md) for reuse. Keep build outputs under ignored output directories and local application data outside the source tree.

- Keep ESTI native to Windows, offline-first, and usable without accounts or a cloud dependency. Keep project data under user control.
- Use native WinUI 3 for the migration target. Apply the [WinUI migration gates](docs/roadmap.md#winui-3-migration) before changing the production desktop entry point.
- Keep the domain and calculation code independent of WPF, SQLite and external parsers. Use application contracts, infrastructure adapters and the existing composition root. Reuse working components and add modules when a roadmap slice needs them.
- Preserve existing workbook data and functions. Version schema changes, create a recoverable backup before migration, and test upgrades from all supported schemas. Use parameterized writes, foreign keys, transactions and stale-edit protection.
- Keep committed inputs, calculation results and their provenance consistent. Reject invalid dimensions and units, stale writes and incomplete calculations explicitly. Preserve pinned resource versions and approved history once supported.
- Use decimal for money and manual quantities. Keep unit, currency, rounding and measurement policies explicit. Keep raw inputs and the evidence needed to reproduce results.
- Record decisions that change architecture, file formats, calculation policy or dependency selection in [the decision register](docs/decisions/README.md). Treat proposed defaults as proposals until resolved. Verify exact dependencies and redistribution terms when adding them.
- Keep user projects, client data, real rates and drawings out of fixtures, logs and commits. Use synthetic or expressly licensed fixtures.
- Follow [Development practices](docs/development-practices.md) and the applicable acceptance checks in [Verification and release](docs/quality-release.md). Report actual results and any checks still outstanding.
- Update maintained documentation when a change makes it inaccurate or a roadmap acceptance criterion requires it. Preserve source documents as historical references. Keep roadmap status tied to verified behavior.

## UI and UX

- Use the installed **UI/UX Pro Max** skill for all UI/UX design, implementation, audits and refinements. Apply it within the existing architecture. Follow approved ESTI specifications and the [desktop design system](docs/desktop-ux.md#material-3-expressive-foundation) before generic skill recommendations.
- For WinUI work, use Material 3 Expressive, adaptive 4/8/12-column composition, native controls, medium density and Excel-style data entry. The [estimate details pilot](docs/decisions/0021-productive-estimate-editor.md) instead uses the pinned AORMS Carbon productive profile and stock WinUI controls; do not copy or override that profile elsewhere without recording adoption. Group forms into related sections and use cards for cohesive content. Reuse centralized typography, spacing, shape and surface tokens.
- Preserve keyboard-first interaction, accessibility, high-DPI behavior and responsiveness. Keep essential commands discoverable and verify changes by launching the actual app and exercising the affected workflow.
- Avoid web-style dashboards, oversized controls, unnecessary cards, excessive whitespace, and incompatible UI frameworks.
- Keep global commands in the shell, creation commands at the page top, and record commands with the affected record. Reuse the persistent bottom-right form action bar with the primary action trailing. Keep destructive confirmations explicit and keyboard accessible.
- Audit each affected screen in the running app. Use tables with shared headers for repeated records, and use dividers, spacing and typography to make sections clear. Check empty and read-only states. Remove redundant controls and preserve a discoverable path to each supported action.
- Keep measurement entry in the workflow from item selection to specification mapping to measurements. Use a keyboard-friendly table with a description, Nos, applicable dimensions, deductions and calculated quantity. Keep item specifications expandable and show the billing unit, rate and amount in aligned columns.
- Enable measurement inputs by unit and orientation. Volume uses length × breadth × depth or height. Area uses the selected pair of length × breadth, length × height or breadth × height. Apply Nos to the calculation and retain a direct quantity field for records that support it.
- Format displayed estimate quantities, rates and amounts to two decimal places. Keep raw values and conversion precision for calculations, apply existing rounding policy, and verify quantities and amounts after saving and reopening a test draft.

## Token efficiency rules

- Inspect only files relevant to the current task and use targeted searches.
- Reuse existing components, utilities and patterns. Preserve the existing architecture and functionality.
- Make minimal, targeted modifications. Leave unaffected files alone.
- Create documentation only when required.
- Run targeted tests first, then broader validation when needed. Preserve correctness, security and adequate test coverage.
- Keep explanations concise and avoid repeated summaries. Report changed files, verification results and unresolved issues.

## Model preferences

| Setting | Preference |
| --- | --- |
| Primary coding model | GPT-6.2 Sol |
| Default reasoning effort | Low |
| Processing speed | Standard |
| Economy model | GPT-6.1 Terra |
| Complex tasks | GPT-6.2 Astra |

Use these preferences where the runtime supports selecting them.
