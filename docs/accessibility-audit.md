# WinUI accessibility audit

**Scope** The WinUI 3 preview shell, navigation, workspace forms, status region, RateCard, and Appearance. Reviewed on 2026-12-02 with the WCAG 2.2 AA criteria and the W3C guidance for non-web software. The production WPF app and exported reports were outside this review. [WCAG 2.2](https://www.w3.org/TR/WCAG22/) · [WCAG2ICT](https://www.w3.org/TR/wcag2ict/)

| Criteria | Finding and change |
| --- | --- |
| 1.3.1 Info and Relationships | Workspace titles now expose heading levels. The workspace has a main landmark, and Appearance exposes the theme choices as one named radio group. |
| 1.4.3 Contrast, 1.4.11 Non-text Contrast | The sidebar logo uses a dark brand surface in Light and Dark. Windows contrast mode uses system window colors and replaces the image with an ESTI text label. Controls retain native selection and focus resources. |
| 1.4.4 Resize Text, 1.4.10 Reflow | Workspace action rows wrap, and the sidebar can collapse. The shell groups commands into three short menu labels. Project references, status messages and headings wrap, and the agreement picker can shrink to fit the workspace. |
| 2.1.1 Keyboard, 2.4.1 Bypass Blocks | F6 moves focus directly into the workspace so keyboard users can bypass the menu and sidebar. Theme choices use native radio controls. |
| 2.4.7 Focus Visible, 2.4.11 Focus Not Obscured | Native focus indicators remain in use. Workspace content scrolls independently of the status area. |
| 2.5.8 Target Size | App command buttons now have a 32-DIP minimum height. Native navigation and radio controls retain their standard sizes. |
| 3.3.2 Labels or Instructions, 4.1.2 Name, Role, Value | Settings exposes a named **App theme** group and explains that Windows contrast themes take priority. |
| 4.1.3 Status Messages | Changes to the status text raise a UI Automation live-region event without moving focus. |

**Appearance** Settings offers System, Light and Dark. System is the default and follows Windows app colors while ESTI is open. The choice is stored with local preferences, including portable preferences. WinUI gives Windows contrast themes priority over the selected app appearance. [Windows theme detection](https://learn.microsoft.com/windows/apps/desktop/modernize/ui/apply-windows-themes) · [Windows contrast themes](https://learn.microsoft.com/windows/apps/design/accessibility/high-contrast-themes)

**Verification scope** The preference regression test covers the System default, persistence and independence from recent-project history. The portable smoke test uses UI Automation to find Settings, confirm the default selection, and switch Dark, Light and System. This is a targeted audit. Full keyboard-only walkthroughs, Narrator usability, live Windows theme switching, Windows contrast themes, 200% scaling across every workspace, and report accessibility still need manual verification.

## Initial preview source review

The review covered the shell, project and office forms, RateCard, agreements, estimates, measurement entry, pricing, rate analysis, and Appearance. The WinUI project references Windows App SDK and shared application and infrastructure projects. The XAML and code compose built-in WinUI 3 controls and panels with native Windows file pickers. The RateCard data template contains stock panels and text blocks. This matches the [native control requirement](decisions/0009-winui-desktop.md).

| WCAG 2.2 | Source finding | What to verify on Windows |
| --- | --- | --- |
| 1.3.1, 3.3.2, 4.1.2 | **Rate analysis lists lack labels.** The component and markup lists have neither visible headings nor explicit accessible names. Other lists, including estimates and RateCard results, set names. | Give each list a visible label and programmatic name. With Narrator, move into each list and confirm its name, selected row, and relationship to the removal action are clear. |
| 2.4.3, 3.2.2 | **Focus and context changes need verification.** The recent-project preference rebuilds Projects from its checkbox event. Selecting a work item or revision also replaces workspace content from a selection-change handler. The shared workspace replacement has no explicit focus handoff. | Change each value with the keyboard. Confirm focus remains on the equivalent control or moves to a logical destination and that the new context is understandable with Narrator. |
| 3.3.1, 3.3.3, 4.1.3 | **Validation feedback is centralized.** Shared command handling writes errors to the polite status region. Messages identify some fields by name, and the shared handler provides no field-level association. | Submit invalid project and estimate values and malformed measurement quantities. Confirm the error is announced, identifies the field and gives a correction where known. Repeat the same error and check whether it is announced again. |
| 1.4.3, 1.4.4, 1.4.10, 1.4.11, 2.4.11, 2.5.8 | **Visual checks remain open.** RateCard titles have no explicit wrapping, and the list has a fixed height within the workspace scroller. Command buttons have a 32-DIP minimum height. | At a narrow window size and with Windows text size and display scale tested independently, check long titles, scrolling, visible keyboard focus and actual target dimensions. Measure text and control contrast in Light, Dark, and Windows contrast themes. |

## Implemented fixes

- Rate analysis now has visible labels tied to the two native lists through UI Automation.
- Changing the recent-project preference refreshes the list in place. Rebuilt work-item, revision, and contractor selectors regain focus after loading. Project, estimate, and measurement editors focus their first field when opened.
- Project and estimate names expose their required state through UI Automation. Failed required-name submissions return focus to the name field and provide inline validation with UI Automation help text. Repeated errors raise the live-region event again. Measurement saves report the row diagnostic when one exists.
- RateCard and sidebar project titles wrap. Narrow-window scrolling, focus visibility, and target dimensions still need interactive checks.

## Verification after fixes

The locked WinUI Release build passed with zero warnings and errors. Windows UI Automation checks with temporary synthetic data passed for the recent-project checkbox, required project-name state and inline error help text, focus after validation and work-item keyboard input, a saved measurement diagnostic, both Rate analysis list names, and RateCard startup. The shared integration suite passed 49 of 52 tests. Three catalogue tests failed because this checkout lacks the bundled `Esti_SOR_CSV` files.

Full keyboard and Narrator walkthroughs, contrast measurements, text and display scaling, and checks of revision and contractor focus remain open. WCAG 2.2 AA conformance remains unverified. [WCAG 2.2](https://www.w3.org/TR/WCAG22/) · [WCAG2ICT](https://www.w3.org/TR/wcag2ict/) · [Microsoft accessibility testing](https://learn.microsoft.com/windows/apps/design/accessibility/accessibility-testing)

When the local catalogue is missing, RateCard and editable agreements show and announce the files needed to recover. Saved agreement lines remain readable. Windows UI Automation verified the recovery message, the saved agreement rate, and continued navigation. The documented catalogue-free test command passed all 49 tests. The three `LocalCatalogue` tests require the original local files.

Windows UI Automation verified equal top-bar button dimensions at window widths of 1,425 and 430 pixels, and invoked all five commands at the narrow width with a synthetic catalogue.

## Second-pass source audit

Reviewed on 2026-12-02 against `main` at `fedc968`. It covered the shell, menus, RateCard, agreements, estimates, measurements, rate analysis and Office. The review environment had no .NET SDK or Windows, so it records source findings and changes only.

| WCAG 2.2 or parity | Finding | Change |
| --- | --- | --- |
| 2.1.1, WPF parity | The WinUI shell had no Ctrl+N, Ctrl+O, Ctrl+S, Ctrl+Shift+S or Ctrl+W shortcuts. The WPF release and user guide document them. | Window-level keyboard accelerators run the matching File command when it is enabled. File menu items show the shortcut text. |
| 1.4.11, 1.4.3 | With an explicit Light or Dark app theme, the caption buttons followed the Windows app mode. They could contrast poorly with the title bar. | The title bar's preferred theme now follows the app theme. System uses the Windows default. |
| 1.3.1, 4.1.2 | The RateCard category buttons in the sidebar did not show or expose the current category. Work items, Notes and Work category did not stretch like the other entries. | The current category uses the accent style and reports **Selected** as its UI Automation item status. All entries stretch to the pane width. |
| 4.1.2, 2.4.6 | Every agreement line had an identically named **Agreement rate override (INR)** field. | Each override field's accessible name includes the work code. |
| 2.4.6, 4.1.2 | A measurement row with a blank description produced an **Edit** button with no row identity. | Rows without a description are named **Row n** in the label and the edit button. Measurement rows have a section heading. |
| 3.3.1, 3.3.2 | Adding a custom work item allowed a blank description. Office records and markups reported a missing name only in the status bar. | These fields use the shared inline required-field validation, which focuses the field. Office editors mark Name as required and focus it on open. |
| 3.2.2, 4.1.3 | Approving a revision, starting the next revision, saving rate analysis, exporting the base CSV and creating a rate version gave no confirmation. **Add work item** in agreements did nothing when no work matched. | Each action reports its result in the status region. An agreement add without a match explains how to find one. |
| 1.3.1, 3.3.2 | Empty agreements, client and contractor lists, measurement rows and RateCard searches showed blank areas. The agreement override instruction appeared only in the status bar. | Each shows a visible empty-state message. The override instruction is shown above the schedule. RateCard status includes the current page. |
| Usability | **Remove selected component** and **Remove selected markup** were enabled with no selection. | They are enabled only when an entry is selected. |

**Verification** Not yet run. On Windows, run the locked Release build, the catalogue-free tests and `installer/Test-WinUIPreview.ps1`. The smoke test now expects the RateCard status `154 records · page 1 of 4`. Then use UI Automation or Narrator to check each shortcut, including the disabled-command case, the RateCard item status, the agreement override names, and caption-button contrast in Light and Dark against the opposite Windows mode.

**Still open** The RateCard result list has a fixed 400-DIP height. Measurement rows and priced lines are text blocks, not a navigable list or table. Full keyboard and Narrator walkthroughs, contrast measurements, and 200% text and display scaling remain outstanding. WCAG 2.2 AA conformance remains unverified.
