# WinUI accessibility audit

**Scope** The WinUI 3 preview shell, navigation, workspace editors, RateCard and Appearance. The review used WCAG 2.2 AA and the W3C guidance for non-web software. WPF and exported reports need separate coverage. [WCAG 2.2](https://www.w3.org/TR/WCAG22/) · [WCAG2ICT](https://www.w3.org/TR/wcag2ict/)

| Criteria | Current implementation |
| --- | --- |
| 1.3.1, 4.1.2 | Headings expose levels and the workspace exposes a main landmark. Breadcrumbs use the stock WinUI control. Rate analysis lists have visible labels and accessible names. RateCard rows expose column names and values. |
| 1.4.3, 1.4.11, 2.4.7 | Controls use native theme brushes and keyboard focus indicators. The sidebar uses a theme-specific logo and a text label in Windows contrast mode. |
| 1.4.4, 1.4.10, 2.4.11 | The sidebar collapses at narrow widths. Action rows and workspace titles wrap. RateCard scrolls horizontally for additional columns and keeps headings visible when scrolling rows vertically. |
| 2.1.1, 2.4.1, 2.4.3 | F6 enters the workspace and dismisses the sidebar overlay. Work-item, revision, and contractor selectors regain focus when rebuilt. Breadcrumb navigation respects unsaved edits. |
| 2.5.8 | Shared workspace command buttons have a 28-DIP minimum height. Menu and navigation items use native sizing. |
| 3.3.1, 3.3.2, 3.3.3, 4.1.3 | Required names are marked in UI Automation. Invalid required-name submissions return focus to the field and display inline guidance. Measurement diagnostics and repeated command errors are announced through the status region. |

**Appearance** The app is light only since [ADR 0047](decisions/0047-one-light-carbon-design.md); findings below that name dark themes are history. Windows contrast themes take priority. [Windows theme detection](https://learn.microsoft.com/windows/apps/desktop/modernize/ui/apply-windows-themes) · [Windows contrast themes](https://learn.microsoft.com/windows/apps/design/accessibility/high-contrast-themes)

## Verification and open checks

Local Windows UI Automation covered menus at a 430-pixel window width, the adaptive sidebar, F6, breadcrumb navigation and both outcomes of its unsaved-edit prompt, required project-name validation, work-item focus, list names, RateCard scrolling and sorting, and switching Light, Dark and System. An isolated run without the catalogue verified the recovery message and continued access to saved agreement rates. See the [roadmap evidence](roadmap.md#evidence) for build and integration-test results.

WCAG 2.2 AA conformance remains unverified. Outstanding checks include full keyboard-only and Narrator walkthroughs, Windows contrast themes, contrast measurements, text and display scaling, revision and contractor focus, target sizes, and exported reports. [Windows accessibility testing](https://learn.microsoft.com/windows/apps/design/accessibility/accessibility-testing)

## Second-pass source audit

Reviewed on 2026-12-02 against `main` at `fedc968`. It covered the shell, menus, RateCard, agreements, estimates, measurements, rate analysis and Office. The review environment had no .NET SDK or Windows, so it records source findings and changes only.

| WCAG 2.2 or parity | Finding | Change |
| --- | --- | --- |
| 2.1.1, WPF parity | The WinUI shell had no Ctrl+N, Ctrl+O, Ctrl+S, Ctrl+Shift+S or Ctrl+W shortcuts. The WPF release and user guide document them. | Window-level keyboard accelerators run the matching File command when it is enabled. Without a menu, the shortcuts are listed in the desktop UX notes and user guide. |
| 1.4.11, 1.4.3 | With an explicit Light or Dark app theme, the caption buttons followed the Windows app mode. They could contrast poorly with the title bar. | The title bar's preferred theme now follows the app theme. System uses the Windows default. |
| 1.3.1, 4.1.2 | The RateCard category buttons in the sidebar did not show or expose the current category. Work items, Notes and Work category did not stretch like the other entries. | The categories are now child items of RateCard in the sidebar, so the current category uses the standard NavigationView selection and its UI Automation selection state. Rate version and Work category moved onto the RateCard page. |
| 4.1.2, 2.4.6 | Every agreement line had an identically named **Agreement rate override (INR)** field. | Each override field's accessible name includes the work code. |
| 2.4.6, 4.1.2 | A measurement row with a blank description produced an **Edit** button with no row identity. | Rows without a description are named **Row n** in the label and the edit button. Measurement rows have a section heading. |
| 3.3.1, 3.3.2 | Adding a custom work item allowed a blank description. Office records and markups reported a missing name only in the status bar. | These fields use the shared inline required-field validation, which focuses the field. Office editors mark Name as required and focus it on open. |
| 3.2.2, 4.1.3 | Approving a revision, starting the next revision, saving rate analysis, exporting the base CSV and creating a rate version gave no confirmation. **Add work item** in agreements did nothing when no work matched. | Each action reports its result in the status region. An agreement add without a match explains how to find one. |
| 1.3.1, 3.3.2 | Empty agreements, client and contractor lists, measurement rows and RateCard searches showed blank areas. The agreement override instruction appeared only in the status bar. | Each shows a visible empty-state message. The override instruction is shown above the schedule. RateCard status includes the current page. |
| Usability | **Remove selected component** and **Remove selected markup** were enabled with no selection. | They are enabled only when an entry is selected. |

**Verification** Not yet run. On Windows, run the locked Release build, the catalogue-free tests and `packaging/Test-WinUIPreview.ps1`. The smoke test now expects the RateCard status `154 records · page 1 of 4`. Then use UI Automation or Narrator to check each shortcut, including the disabled-command case, the RateCard item status, the agreement override names, and caption-button contrast in Light and Dark against the opposite Windows mode.

**Still open** The RateCard result list has a fixed 400-DIP height. The measurement book exposes named native inputs and row buttons, with Enter moving down the current column. Priced lines still need structured navigation and screen-reader testing. Full keyboard and Narrator walkthroughs, contrast measurements, and 200% text and display scaling remain outstanding. WCAG 2.2 AA conformance remains unverified.

## Measurement navigation and save re-audit

On Windows 11 build 26300, the published app opened an editable synthetic estimate. UI Automation verified Enter moving down the same column and appending a blank measurement row. The save command remained visible, F6 focused it, and activating it displayed “Measurements saved.” The workbook SHA-256 changed after the save. Selecting the already-active workspace tab no longer dispatches navigation that can trigger the discard prompt. The audit did not exercise screen readers or alternate DPI settings.

## Beta.5 cutover review

The relocated package passed its 550 and 1400-DIP layout regression and UI Automation checks for control names, keyboard focus, inline validation and disabled state. Windows High Contrast activated text branding and preserved those interactions and the accessible chart name at 168 DPI (175%). The test restored the original contrast and display settings. This monitor exposed scale steps through 175%. The shared palette checks also passed text, primary-action and chart contrast thresholds.

The WinUI estimate exported JSON, Excel and PDF. The PDF had selectable text and no structural tags, so reading order and report table semantics still need work. Whole-workflow keyboard-only and Narrator checks, independent 200% text and display scaling, and exported report accessibility remain required before claiming WCAG 2.2 AA conformance. [WCAG2ICT](https://www.w3.org/TR/wcag2ict/)

## Audit of ESTI, ESTI-Builder and Esti Admin, 2026-12-23

Version `3ebe90d`, against WCAG 2.2 AA as applied to non-web software. No application code was changed.

**Method.** A read-only UI Automation scan at 1140 × 760, 100% scaling, dark theme: the pages of the menus other than File in ESTI (48) and ESTI-Builder (49), Esti Admin's three administration pages, and eight ESTI editors. Contrast was calculated from the shared tokens for White, Gray 10, Gray 90 and Gray 100. Selected controls were reviewed in the source.

### Findings

| # | Criterion | Apps | Finding | Suggested change |
| --- | --- | --- | --- | --- |
| 1 | 1.4.11 | ESTI-Builder, ESTI | Schedule timeline: non-critical bars are the accent colour at 45% opacity, 1.9 to 2.5:1 against the page (3:1 needed). Critical and non-critical differ by strength only; the task table states "critical" in words. Calculated from source, not viewed. | Use a solid second token and an outline or pattern for non-critical bars. |
| 2 | 2.5.7 | ESTI, ESTI-Builder | Quantity mapper and mapped item canvas: a node moves by dragging or arrow keys only. Wires already have a select-then-select route. From source. | Add move commands, or select a node and then click its new place. |
| 3 | 2.4.6, 4.1.2 | ESTI, ESTI-Builder (ESTI scanned) | Measurement rows repeat the same names on every row: Location or description, Nos, Length, Height, Deduct, Remove row, Formula and notes. Mapped item nodes repeat Input name, Kind of input and the port names. | Include the row number or node name in each accessible name. |
| 4 | 1.1.1 | ESTI, ESTI-Builder | The logo on the Help pages has no name and is exposed to screen readers. The DXF drawing image also has none; the shape list beside it is the text route. | Name the logo or hide it from assistive technology; name the drawing with its file and shape count. |
| 5 | 1.4.10 | ESTI (seen), ESTI-Builder | At the default window size the sidebar cuts "Agreement schedule" to "Agreement schedu". | Widen the sidebar or wrap the label. |
| 6 | 2.2.1 | All, with sign-in on | The 15-minute idle lock gives no warning and cannot be adjusted. It keeps the page and unsaved entries. From source. | Warn before locking, or let the administrator set the period. |
| 7 | 1.3.1 | All that export PDF | PDF reports are untagged. This is the recorded choice in [ADR 0024](decisions/0024-tagged-pdf-output.md). | Excel and CSV remain the accessible route. |

### Passed in this scope

- No unnamed buttons, fields, lists or menu entries on the scanned pages; table rows are named from their columns.
- Text, link, danger and button colours meet 4.5:1 in all four themes (lowest 4.55:1). Status icon colours meet 3:1 except the warning yellow on light themes, which carries a dark glyph and text.
- Headings, a main landmark and announced status messages are present in the source.
- The small targets reported were rows cut off by the edge of a list, or text commands (17 DIP high) that appear to meet the 24 DIP spacing exception.

### Not checked

Narrator and keyboard-only walkthroughs, 200% scaling and Windows contrast themes (skipped at the owner's request), light-theme screens, focus obscuring, dialogs, ESTI-Builder editors, Esti Admin's sign-in and its File, Company and Help pages, narrow windows, and the separate zoning calculators. This audit does not establish WCAG 2.2 AA conformance.

### Fixes to findings 1 to 5, 2026-12-23

| # | Change | Checked on screen |
| --- | --- | --- |
| 1 | Both kinds of bar use the full accent colour: critical bars are filled, bars with float are outlined, and each bar's name says when it is critical. | Yes, ESTI-Builder, dark theme |
| 2 | The mapper toolbar has **Move node**: select a node, choose it, then click the new place. The canvas now fills the visible area. | Yes, ESTI quantity mapper. The mapped item canvas uses the same code and was not opened. |
| 3 | Measurement row controls are named with their row and item; mapped item dimensions with their row and item name; mapper nodes of one kind are numbered. | Measurement rows yes. Mapped item dimensions and numbered nodes no. |
| 4 | The Help page logo and the DXF drawing image are named. | Yes, ESTI |
| 5 | The sidebar is 232 wide instead of 216. | Yes, ESTI-Builder |

Finding 6, the idle lock, is open. The checks listed under Not checked were not repeated.
