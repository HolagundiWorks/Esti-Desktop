# Desktop UX

The WinUI preview follows Windows appearance by default. Open **Settings → Appearance** to select System, Light, or Dark. Press F6 to move keyboard focus into the workspace. Ctrl+N, Ctrl+O, Ctrl+S, Ctrl+Shift+S and Ctrl+W match the WPF project commands. There is no menu bar or File menu. See the [WinUI accessibility audit](accessibility-audit.md) for findings and verification scope.

**Migration target** ESTI is moving to native WinUI 3. Keep one main window. Its bottom bar shows the status and opens two tool windows: the SOR item reference and a calculator, which close with ESTI. The left sidebar holds Projects, the open project, Office and Resources navigation, and branding. Workbook commands are on the Projects and Project details pages. Use Carbon semantic tokens through WinUI resources and preserve native keyboard, scaling and high-contrast behavior. The WPF implementation described below is the existing release baseline and parity reference. [WinUI migration decision](decisions/0009-winui-desktop.md)

The preview uses the stock WinUI TitleBar on Windows configurations that support title-bar customization. Windows supplies the caption buttons and provides its standard title bar on other configurations. A 248-DIP sidebar sits beside a workspace with a status footer. The sidebar has no separate menu bar. Projects sits at the top. Project workspace appears only while a workbook is open. Its tabs are Project details, Design and specifications, Estimates, and Contracts and billing. Design tabs cover buildings and levels, element families, project specifications, and measured elements. Contract tabs cover the agreement schedule and RA bills. Office and Resources remain available from the sidebar. RateCard expands in place to list Materials, Work items, Notes, Labour and Hire charges, and its page holds the Rate version and Work category pickers. Every sidebar item has an icon so the compact pane stays usable. The sidebar shows the open project's name and number when available, and its footer logo follows the appearance theme. Projects groups recent files and their preference together, indicates when the list is empty or turned off, and enables recent-file actions when a file is selected.

The Projects page offers New project, Open project and Open as read-only, a shortcut back to the open project with Close project, the recent-project list, and a Restore group with Restore backup and Restore project package. Project details shows Edit project details, Save project as and Close project, and a Backup and exchange group with Create backup, Export project package and the pinned-resource export and import. Read-only workbooks hide the commands that write. Each editor has its own save button. Ctrl+S uses the same validation and save operation as the current project details, estimate, measurement, rate analysis, or agreement editor.

The Project group opens the project list and, when a workbook is open, its details, estimates and agreement.

The title bar shows the ESTI title. The Navigation button opens and closes the adaptive sidebar. On configurations that use the standard Windows title bar, the NavigationView provides the toggle. At narrow widths, F6 dismisses the sidebar overlay and moves focus into the workspace.

Nested workspaces show a breadcrumb trail above the workspace. Select an ancestor to return to it. The app asks whether to discard unsaved edits before leaving an editor.

Project details group fields into Overview, Client and contractor, Office and engineers, and Files and backups. Read-only and editable details share the same card hierarchy for common fields. Inline tabs retain unsaved fields while switching sections of the same form. Navigation between editors uses the existing unsaved-edit guard. Building setup groups the datum and each building into tabs. Open estimates and running-account bills have tabs for their respective measurement, pricing or abstract work.

The WinUI shell uses square corners and surface colors to separate the sidebar and workspace. Fields and keyboard focus keep their native outlines.

The project sidebar and menu commands use 16-DIP Segoe Fluent line icons with Windows theme colors and accessible text labels.

## Shell and components

### Estimating workflow case study

Autodesk Takeoff starts with a work scope, associates takeoff types and quantities with that scope, then exposes quantity details, unit cost and total cost in its inventory. Follow the same sequence in ESTI's single window using its own terminology and Carbon controls. Open a saved estimate, add a scoped work item from the catalogue or manually, enter or link measurements, and review pricing on the selected item. The measurement register remains the return point from pricing. [Autodesk takeoff workflow](https://help.autodesk.com/cloudhelp/ENU/Takeoff-Takeoff/files/Performing_Takeoff.html) · [Autodesk inventory](https://help.autodesk.com/cloudhelp/ENU/Takeoff-Takeoff/files/Inventory.html)

The dark shell header uses the supplied ESTi vector mark. Its WPF geometry preserves the master paths, colors and clear space from [the dark logo](../assets/brand/logos/esti-dark.svg). The executable uses [the blue Windows icon](../assets/brand/icons/esti-blue.ico). WPF windows use the [matching PNG](../assets/brand/icons/esti-blue-64.png). Keep these resources aligned with the [brand kit](../assets/brand/README.md) when updating the artwork.

Use native WPF/XAML and IBM Plex Sans and Mono. The shared palette uses the official Carbon Gray 10 semantic color tokens from `@carbon/themes` 11.86.0. The branded header uses the Gray 100 `background` token. Use the token names directly for new UI colors, including control states and drawing overlays. Windows high contrast uses system brushes. Keep spacing aligned to Carbon and document keyboard interaction for reusable controls. [WPF token dictionary](../src/Esti.UI.Carbon/Carbon.xaml) · [Carbon color tokens](https://www.carbondesignsystem.com/building-blocks/foundations/color/tokens)

| Surface | Working contract |
| --- | --- |
| Home / Projects | New, open, recent search, duplicate, archive and locate missing. Update recent records after successful operations. |
| Overview and project setup | Identity, parties, selected estimate scope, warnings and optional location hierarchy |
| Resources and project resources | Search versions, preview imports, add pinned definitions and review updates |
| Estimates and revisions | Create/select estimates, edit drafts, validate/approve and compare. Explain read-only state on approved revisions. |
| Item register and measurement sheet | Open item detail, edit and navigate cells, inspect units, results and provenance, show totals and diagnostics |
| Drawings and relationships | Work with a document tab and adjacent measurement sheet. Preview and confirm linked or generated measurements. |
| Rate analysis, abstract and BOQ | Review basis and rates, inspect adjustments, select priced or unpriced issue schedule |
| Reports and settings | Preview/export from a selected snapshot and configure local defaults |

Plan for a menu, primary navigation, document tabs, contextual toolbar, optional project tree and properties panel, a central workspace and a status bar. Keep layouts and tab preferences local. Handle loading, empty, ready, validating, read-only and recoverable failure states. Preserve work on recoverable failures and confirm discard of outstanding edits. Large import and recalculation tasks need cancellation and dispatcher-safe result publication.

## Interaction and accessibility

| Interaction | Keys |
| --- | --- |
| Project file commands | Ctrl+N / O / S / Shift+S |
| Context help in WinUI | F1 |
| Editing history | Ctrl+Z / Y |
| Grid editing and search | Ctrl+C / V / D / F, F2, Enter, Tab, Esc |
| Print or report preview | Ctrl+P |

Scope commands to the active document and preserve normal text editing. The measurement grid needs virtual rows and columns, visible frozen headers, resize, grouping, range selection, a formula bar, TSV clipboard support, fill-down and actionable cell-level validation. Computed cells display their provenance and have a readable reason for being read-only. Verify keyboard-only completion, focus visibility and restoration, UI Automation names and roles, high contrast, text scaling and DPI behavior. Use text or accessible status announcements alongside color.

The shipped shell exposes project details, an Estimates tab and backup commands. The larger workspaces and component states above are implementation targets.
