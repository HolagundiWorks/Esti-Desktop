# ARTO development instructions

## Start here

1. Read [the documentation index](docs/README.md), [roadmap](docs/roadmap.md) and [decision register](docs/decisions/README.md).
2. Read the handbook sections and maintained documents linked by the selected roadmap item. Inspect the relevant code, tests, local instructions and working tree before editing.
3. Follow the user's requested scope. For a general request to continue, take the first unblocked roadmap item. Deliver a testable slice through its normal application entry point and update the item's evidence.

## Repository rules

- Use the [repository structure](docs/REPOSITORY_STRUCTURE.md) for file placement and the [component catalogue](docs/architecture/component-catalogue.md) for reuse. Keep build outputs under ignored output directories and local application data outside the source tree.

- Keep ARTO native to Windows, offline-first, and usable without accounts or a cloud dependency. Keep project data under user control.
- Use native WinUI 3 for the migration target. Apply the [WinUI migration gates](docs/roadmap.md#winui-3-migration) before changing the production desktop entry point.
- Keep the domain and calculation code independent of WPF, SQLite and external parsers. Use application contracts, infrastructure adapters and the existing composition root. Reuse working components and add modules when a roadmap slice needs them.
- Preserve existing workbook data and functions. Version schema changes, create a recoverable backup before migration, and test upgrades from all supported schemas. Use parameterized writes, foreign keys, transactions and stale-edit protection.
- Keep committed inputs, calculation results and their provenance consistent. Reject invalid dimensions and units, stale writes and incomplete calculations explicitly. Preserve pinned resource versions and approved history once supported.
- Use decimal for money and manual quantities. Keep unit, currency, rounding and measurement policies explicit. Keep raw inputs and the evidence needed to reproduce results.
- Record decisions that change architecture, file formats, calculation policy or dependency selection in [the decision register](docs/decisions/README.md). Treat proposed defaults as proposals until resolved. Verify exact dependencies and redistribution terms when adding them.
- Keep user projects, client data, real rates and drawings out of fixtures, logs and commits. Use synthetic or expressly licensed fixtures.
- Follow [Development practices](docs/development-practices.md) and the applicable acceptance checks in [Verification and release](docs/quality-release.md). Report actual results and any checks still outstanding.
- Update maintained documentation when a change makes it inaccurate or a roadmap acceptance criterion requires it. Preserve source documents as historical references. Keep roadmap status tied to verified behavior.

## Data and drawing rules

These apply to new work in every application, including COBIT and ARTO Admin.

- Store only data entered or generated in an ARTO application. Do not attach or store outside documents, PDFs or site photos. The company logo is the one image kept.
- Bring outside data in from CSV only, validated and written into the database. Do not keep the CSV as a record. Files that ARTO applications produce for each other are app data.
- The only drawing file an app loads is DXF. The user loads it and takes quantities from it.
- Apps do not open, link or store DWG files. DWG work stays in AutoCAD or other CAD software and reaches ARTO through the CAD Kit.
- Do not take off quantities from PDF drawings.
- PDF and Excel are export formats for reports, never inputs.
- Data already stored under earlier rules stays readable.

## UI and UX

These rules are fixed by the owner and apply to every app: ARTO, COBIT, ARTO Admin, ARTO Takeoff, BYLO Calc, the ARTO CAD Kit, the ARTO and COBIT phone apps and the PC pages they serve. The [UI and UX guidelines](docs/design/ui-ux-guidelines.md) give the detail. Read them before any UI work.

- **Light theme only.** Do not add a dark theme, a theme setting or a check of the system theme. Keep Windows contrast themes working.
- **Same UX in every app.** Steps, order, names, icons and results of a task match the other apps. Only the UI and its components differ by platform. Before you build a screen, look at how the other apps do the same task.
- **Phone:** keep the current mobile UI, and keep ARTO and COBIT alike.
- **Desktop:** Microsoft Fluent 2 through native WinUI 3 controls, with Carbon color schemes only. Do not show Fluent, Material or Windows accent colors, and do not replace native control templates.
- **Carbon styling** is visible in every app: White theme, Carbon Blue 60 for actions, Carbon icons, rules instead of boxes.
- **Noto Sans** is the only typeface, in apps and PDFs.
- **Ultra compact sizing** in every app: 28 for buttons, 13 for text, 16 for icons, 12 for gutters. On Windows inputs and rows are 28 too. On the phone inputs are 32 and rows 36.
- **Speed comes first.** Prefer a native control to a custom one, and no decoration that costs time to load or draw.
- **Shared design tokens.** Take every color, size, space and font from [tokens.json](assets/design-tokens/tokens.json). Never write a hex color, font name or new size in app code. To change a value, edit that file, run `scripts/Export-DesignTokens.ps1` and `scripts/Test-DesignTokens.ps1`, and update every platform copy in the same change. Phone changes go through the [phone and web handover](docs/design/phone-and-web-handover.md).
- Record an exception in the guidelines before you build it.

For the Windows apps:

- Use the installed **UI/UX Pro Max** skill for all UI/UX design, implementation, audits and refinements. Apply it within the existing architecture. Follow the rules above, approved ARTO specifications and the [desktop design system](docs/desktop-ux.md#carbon-and-winui-foundation) before generic skill recommendations.
- Use IBM Carbon for color and icons, and native WinUI 3 for control templates, shell and Windows interaction. Respect High Contrast.
- Use Noto Sans for interface text, numbers and technical values. Use the shared spacing, adaptive 4/8/16-column layouts and Carbon Productive motion for custom animations. Group related fields horizontally when space allows. Use shared form, list-detail, data workspace and editor-inspector patterns with restrained surfaces.
- Consume shared semantic tokens and layout primitives. Use ThemeResource for colors and maintain the Light and High Contrast resources. Introduce reusable patterns centrally before adoption across applications. Preserve native templates, Fluent icons, Windows shortcuts and focus conventions. Use WinUI-compatible visualizations.
- Verify each screen for theme consistency, responsive layout, keyboard navigation, accessibility, display scaling, semantic colors and visual hierarchy. Document and justify exceptions in the desktop design guide.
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
