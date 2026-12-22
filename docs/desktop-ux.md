# Desktop UX

The WinUI preview follows Windows appearance by default. Open **Settings → Appearance** to choose System, White, Gray 10, Gray 90, or Gray 100 and set command density. Press F6 to move keyboard focus into the workspace. Ctrl+N, Ctrl+O, Ctrl+S, Ctrl+Shift+S and Ctrl+W match the WPF project commands. There is no menu bar or File menu. See the [WinUI accessibility audit](accessibility-audit.md) for findings and verification scope.

**Migration target** ESTI is moving to native WinUI 3. Keep one main window. Its bottom bar shows status and toggles the read-only SOR reference, which keeps its version, search and selection while hidden. The left sidebar holds Projects, the open project, Office and Resources navigation, and branding. Workbook commands are on the Projects and Project details pages. Use the shared Carbon visual tokens through WinUI resources and preserve native keyboard, scaling and high-contrast behavior. The WPF implementation described below is the existing release baseline and parity reference. [WinUI migration decision](decisions/0009-winui-desktop.md)

The preview uses the stock WinUI TitleBar on Windows configurations that support title-bar customization. Windows supplies the caption buttons and provides its standard title bar on other configurations. A 200-DIP sidebar sits beside a workspace with a status footer. The sidebar has no separate menu bar. Projects sits at the top. Project workspace appears only while a workbook is open. Its tabs are Project details, Design and specifications, Estimates, and Contracts and billing. Design tabs cover buildings and levels, elements and specifications, level assignments, and measured elements. Contract tabs cover the agreement schedule and RA bills. Office and Resources remain available from the sidebar. RateCard expands in place to list Materials, Work items, Notes, Labour and Hire charges, and its page holds the Rate version and Work category pickers. Every sidebar item has an icon so the compact pane stays usable. The sidebar shows the open project's name and number when available, and its footer logo follows the appearance theme. Projects groups recent files and their preference together, indicates when the list is empty or turned off, and enables recent-file actions when a file is selected.

The Projects page offers New project, Open project and Open as read-only, a shortcut back to the open project with Close project, the recent-project list, and a Restore group with Restore backup and Restore project package. Project details shows Edit project details, Save project as and Close project, and a Backup and exchange group with Create backup, Export project package and the pinned-resource export and import. Read-only workbooks hide the commands that write. Each editor has its own save button. Ctrl+S uses the same validation and save operation as the current project details, estimate, measurement, rate analysis, or agreement editor.

The title bar shows the ESTI title. Below it, **File, Project, Office, Reference and Help** are top tabs, and a fixed 216-DIP side panel lists the open tab's items; this replaces the dropdown menus and the second-level page tabs. Selecting a tab opens its first page. Project items are disabled until a workbook is open. RateCard and More help topics expand in place. Only an open estimate keeps tabs on the page (register, measurements, pricing). **Ctrl+,** opens Settings and F6 moves focus into the workspace.

Nested workspaces show a breadcrumb trail above the workspace. Select an ancestor to return to it. The app asks whether to discard unsaved edits before leaving an editor.

Project details group fields into Overview, Client and contractor, Office and engineers, and Files and backups. Office and engineers shows only the assigned preparer and checker. Read-only and editable details share the same card hierarchy for common fields. Inline tabs retain unsaved fields while switching sections of the same form. Navigation between editors uses the existing unsaved-edit guard. Building setup groups the datum and each building into tabs. Open estimates and running-account bills have tabs for their respective measurement, pricing or abstract work.

Command rows wrap at the available workspace width and keep keyboard order. Project details gives Edit project details the primary position and groups workbook commands separately from import and export. The estimate register separates creation from selected-estimate actions. Measured-element actions appear with the selected item, and bill reports sit apart from editing commands.

Grouped sections use a one-DIP Carbon divider beneath the heading. Common commands pair Carbon icons with visible, accessible labels. Confirmations and export prompts share a content area that grows for longer text and scrolls within the available window height. Native confirmation buttons and Escape behavior remain available.

## Carbon and WinUI foundation

Open **Settings → Component gallery** to inspect native command, input, selection and feedback controls. Tab through the examples to inspect focus. Select **Disable sample fields** to compare disabled inputs with the read-only reference and disabled command. Use **Validate fields** with an empty item reference to see inline validation and focus return. Repeat the checks with Gray 10 and Gray 100 in ESTI Appearance, and with High Contrast and display scaling in Windows Settings.

Carbon defines visual appearance, layout and custom motion. WinUI 3 supplies native templates, Fluent icons, navigation, Windows keyboard and focus behavior, accessibility, window management and compatible data visualization. System appearance follows Windows with Carbon Gray 10 light and Gray 100 dark. Primary command states use Carbon Blue. Semantic feedback uses shared success, warning, error and information roles with text or icons as appropriate. High Contrast uses Windows brushes. [Carbon color](https://www.carbondesignsystem.com/building-blocks/foundations/color/overview)

The workspace uses 4 DIP for micro spacing, 8 for related controls, 12 for gutters, 16 for padding, 24 between sections and 32 at major transitions. IBM Plex Sans is the interface font for text and numeric values. Page titles use 20 DIP, section titles use 16 DIP, body text uses 14 DIP and captions use 12 DIP. Buttons and inputs are Carbon small, 32 DIP; the Comfortable command setting uses medium, 40 DIP; actions inside tables and measurement sheets are 24 DIP ghost buttons. The adaptive navigation pane is 200 DIP when expanded. [WinUI resources](../src/Esti.WinUI/App.xaml)

The shared grid responds to the **available workspace width** after navigation and padding. It has 4 columns below 600 DIP, 8 from 600 DIP, and 16 from 840 DIP. Use full-width composition for a single section, paired composition for related forms, and a collection for repeated sections spanning four columns each. For overview pages, use a 10/6 main-and-aside split at expanded width and stack sections at smaller widths. Use typography and dividers for ordinary grouping. Reserve tonal cards for grouped actions or records that need a distinct surface. [Shared WinUI layout](../src/Esti.WinUI/WorkspaceLayout.cs)

Workspace pages share a level-one title, divider, padding and vertical scrolling. The Projects overview pairs recent projects with help and recovery at expanded widths. List-detail pages keep the list before the selected record at every width. They stack in four columns, split evenly in eight, and use a 6/10 split in sixteen. Editor-inspector pages keep form fields before the inspector. At expanded widths they use 10 columns for the editor and six for evidence or branding. The existing form action bar remains available while the content scrolls.

Use Carbon Productive motion tokens for custom transitions and honor Windows animation settings. The [shared WinUI dictionary](../src/Esti.UI.Carbon/Carbon.WinUI.xaml) lives with the Carbon design assets and is compiled by the WinUI host. Its High Contrast palette delegates to Windows system colors. ESTI owns its branding. White and Gray 90 remain explicit legacy appearance options to preserve saved preferences. Verify each screen in both themes and High Contrast at narrow and wide layouts, with keyboard and display scaling. Document and justify exceptions here. Track adoption in the [design system rollout](roadmap.md#carbon-and-winui-design-system-rollout).

The compact specification's complete component gallery, CAD workspace, spreadsheet interaction coverage, multi-monitor and DPI screenshot matrix, and independent AutoCAD visual calibration remain open. Command density applies to the shared buttons and status controls covered in this slice. Native navigation, tabs and input templates retain their own sizing.

Use the shared field grid for short inputs within a section. It uses 12-DIP gutters and keeps controls in reading and keyboard order as they wrap. Office forms group identity, contact details, tax and registration, with logos in a separate area when applicable. Agreement screens separate contractor and rate settings from reports and quotes and give the schedule table the full width. The billing register pairs contractor and agreement details with bill creation.

Building setup separates floor generation from individual level edits in **Floor setup** and **Level details**. Measurement, finishes, openings and reinforcement forms group identification, dimensions and source evidence. Estimate review separates the activity trace from contractual decisions. Rate analysis groups rounding, manual rates, components and markups.

Building-item estimating uses three screens in the same workspace. Scope of work uses checkbox sections in the adaptive grid. Select specifications uses collapsible, multi-select lists. Enter measurements uses a full-width table with descriptions, levels, dimensions and source references. Tab moves between controls and Enter moves down the current text column.

The estimate measurement book uses native text fields, compact command targets, right-aligned numeric cells and labelled Carbon icons for row commands. Enter moves down the active column, skips protected rows and creates an empty row after the last populated editable row when needed. Changing focus does not save the workbook.

Project, office, building, scope and estimate forms use a persistent bottom-right action bar. The same bar holds RA bill commands and save actions for rate analysis, specification assignments, measured elements, wall openings, room finishes and reinforcement inputs. Secondary form actions precede the primary action. F6 enters the visible action bar or the workspace. Estimate navigation uses the register, measurement and pricing tabs.

On Windows 11 build 26300, UI Automation opened a synthetic estimate in the published WinUI app, located both row commands by name, and verified Enter navigation through existing rows and into a newly appended row. The UI trial did not confirm the save notification. The workbook regression suite passed.

The WinUI shell uses tonal surfaces and native keyboard focus outlines. Tabular cells retain square edges for alignment.

The project tabs and menu commands use 16-DIP Segoe Fluent line icons with Windows theme colors and accessible text labels.

## Shell and components

The shell uses shared visual treatment for the form action bar and status band. Status messages stay compact and expose their full text on hover. Shell shortcuts defer to native modal dialogs while they are open. Dialog content scrolls within the available height and destructive confirmations keep the safer default action.

The component gallery shows a sample bill chart. The RA bill register offers **Recent final bill amounts (INR)** when at least two final bills have complete amounts. Bars show up to twelve final bills on a zero-based scale. The table retains the exact amounts. Charts use shared Carbon ink and series colors and a 110 ms Productive entrance fade. Windows High Contrast and disabled animations suppress the custom fade. [Chart library decision](decisions/0021-winui-charts.md)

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

## Page layout and button places

A button has one of three places, plus the dialog that asked for it:

| Place | Holds |
| --- | --- |
| Top bar, beside the page heading | Actions on the page: New, Edit, Back. The primary is rightmost. At most three; further ones go into "More actions". |
| Bottom bar | Actions that finish a form: Cancel, then Save or the other primary. |
| Card or dialog | Actions on that content only. |

Page content sits in Carbon tiles (`WorkspaceTile`, the background colour on the page layer, 16 DIP padding). Build sections with `WorkspaceSection` or `Card`. `LayoutPage` runs after each page is built: it moves loose page-level buttons to the top bar, puts other loose content into cards, and keeps a Cancel pair in the bottom bar. The measurement book is not carded, so it keeps its width.

## Grid, tables and icon buttons

Spacing follows the Carbon 2x grid: an 8 DIP mini unit, 16 DIP gutters and margins, and 4, 8 or 16 columns at the 672 and 1056 DIP breakpoints. Selectable records use `AsTable` (header row, ruled 32 DIP rows, right-aligned figures). Single-selection tables page at 25 rows with a range and previous and next buttons; multiple-selection lists scroll. File work runs through `Working`, which shows a loading dialog after 300 ms and blocks input until it ends. `AddTip` puts a short explanation in a popover beside a section heading. Read-only key and value pairs use a structured list. Back, Edit, Remove, Undo, Redo, Previous and Next are icon buttons with a tooltip; other buttons keep short text labels, with an ellipsis where a file dialog follows. Icons and empty-state pictograms are Carbon artwork ([ADR 0029](decisions/0029-carbon-artwork.md)); side panel items carry a 16 DIP icon.

## Buttons

Buttons follow Carbon's [button](https://carbondesignsystem.com/components/button/usage/) and [forms](https://carbondesignsystem.com/patterns/forms-pattern/) guidance. Create them with `Action`, which picks the kind from the role; `CarbonButtons` holds the rules.

| Kind | Use |
| --- | --- |
| Primary (filled blue) | The one main action of a page or form bar |
| Secondary (filled gray) | Cancel or Back beside a primary |
| Tertiary (outlined) | Other standalone actions |
| Ghost (text) | Actions in tables and measurement sheets, Undo and Redo |
| Danger ghost (red text) | Remove, Delete, Discard, Unlink |

Labels are left-aligned with 16 DIP padding and any icon at the trailing edge. A group of two or three is 16 DIP apart and equally wide. Rows inside a card put the primary first; the top and bottom bars put it last, at the right. Exceptions: native `ContentDialog` buttons keep the Windows order and sizing, and rows of four or more keep natural widths.

## Field widths, view and edit, and command placement

Inputs use standard widths inside the shared grid: 160 DIP for numbers, dates and codes, 320 for choices and standard text, 480 for names and other single-line text, and the readable form width of 680 for multi-line text. A field is never narrower than its label (up to 320), so labels do not wrap. A control that sets its own width keeps it.

A saved record that is edited in place opens read-only. Its Edit command is the first command under the page heading. Choosing it unlocks the inputs and shows the persistent bottom-right action bar with Cancel before the save commands and the primary save last. Cancel reloads the saved values after the unsaved-edit check, and saving returns the page to read-only. Project details, Office records, Building and levels, Scope of work and Project zoning follow this pattern. Creation commands stay at the top of the page, and the action bar is hidden while a page is read-only.
