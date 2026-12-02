# Desktop UX

The WinUI preview follows Windows appearance by default. Open **Settings → Appearance** to select System, Light, or Dark. Press F6 to move keyboard focus into the workspace. Ctrl+N, Ctrl+O, Ctrl+S, Ctrl+Shift+S and Ctrl+W match the WPF project commands and are shown in the File menu. See the [WinUI accessibility audit](accessibility-audit.md) for findings and verification scope.

**Migration target** ESTI is moving to native WinUI 3. Keep one window with a File, Project, Office, and Resources menu bar. Keep project navigation and branding in the left sidebar. Use Carbon semantic tokens through WinUI resources and preserve native keyboard, scaling and high-contrast behavior. The WPF implementation described below is the existing release baseline and parity reference. [WinUI migration decision](decisions/0009-winui-desktop.md)

The preview uses the stock WinUI TitleBar on Windows configurations that support title-bar customization. Windows supplies the caption buttons and provides its standard title bar on other configurations. A 248-DIP sidebar sits beside a workspace with a fixed menu header and status footer. The native WinUI MenuBar groups company settings, clients, and contractors under Office, and RateCard under Resources. The sidebar shows the open project's name and number when available, and its footer logo follows the appearance theme. Projects groups recent files and their preference together, indicates when the list is empty or turned off, and enables recent-file actions when a file is selected.

The File menu enables workbook commands according to the active editor and workbook access. Save project uses the same validation and save operation as the current project details, estimate, measurement, rate analysis, or agreement editor.

The Project menu opens the project list and provides shortcuts to details, estimates, and agreement when a workbook is open.

The title bar shows the ESTI title. The Navigation button opens and closes the adaptive sidebar. On configurations that use the standard Windows title bar, the NavigationView provides the toggle. At narrow widths, F6 dismisses the sidebar overlay and moves focus into the workspace.

Nested workspaces show a breadcrumb trail below the menu bar. Select an ancestor to return to it. The app asks whether to discard unsaved edits before leaving an editor.

The WinUI shell uses square corners and surface colors to separate the sidebar and workspace. Fields and keyboard focus keep their native outlines.

The project sidebar and menu commands use 16-DIP Segoe Fluent line icons with Windows theme colors and accessible text labels.

## Shell and components

### Estimating workflow case study

Autodesk Takeoff starts with a work scope, associates takeoff types and quantities with that scope, then exposes quantity details, unit cost and total cost in its inventory. Follow the same sequence in ESTI's single window using its own terminology and Carbon controls. Open a saved estimate, add a scoped work item from the catalogue or manually, enter or link measurements, and review pricing on the selected item. The measurement register remains the return point from pricing. [Autodesk takeoff workflow](https://help.autodesk.com/cloudhelp/ENU/Takeoff-Takeoff/files/Performing_Takeoff.html) · [Autodesk inventory](https://help.autodesk.com/cloudhelp/ENU/Takeoff-Takeoff/files/Inventory.html)

The dark shell header uses the supplied ESTi vector mark. Its WPF geometry preserves the master paths, colors and clear space from [the dark logo](../ESTi-brand-kit/logos/esti-dark.svg). The executable uses [the blue Windows icon](../ESTi-brand-kit/icons/esti-blue.ico). WPF windows use the [matching PNG](../ESTi-brand-kit/icons/esti-blue-64.png). Keep these resources aligned with the [brand kit](../ESTi-brand-kit/README.md) when updating the artwork.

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
| Editing history | Ctrl+Z / Y |
| Grid editing and search | Ctrl+C / V / D / F, F2, Enter, Tab, Esc |
| Print or report preview | Ctrl+P |

Scope commands to the active document and preserve normal text editing. The measurement grid needs virtual rows and columns, visible frozen headers, resize, grouping, range selection, a formula bar, TSV clipboard support, fill-down and actionable cell-level validation. Computed cells display their provenance and have a readable reason for being read-only. Verify keyboard-only completion, focus visibility and restoration, UI Automation names and roles, high contrast, text scaling and DPI behavior. Use text or accessible status announcements alongside color.

The shipped shell exposes project details, an Estimates tab and backup commands. The larger workspaces and component states above are implementation targets.
