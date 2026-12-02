# WinUI accessibility audit

**Scope** The WinUI 3 preview shell, navigation, workspace editors, RateCard and Appearance. The review used WCAG 2.2 AA and the W3C guidance for non-web software. WPF and exported reports need separate coverage. [WCAG 2.2](https://www.w3.org/TR/WCAG22/) · [WCAG2ICT](https://www.w3.org/TR/wcag2ict/)

| Criteria | Current implementation |
| --- | --- |
| 1.3.1, 4.1.2 | Headings expose levels and the workspace exposes a main landmark. Breadcrumbs use the stock WinUI control. Rate analysis lists have visible labels and accessible names. RateCard rows expose column names and values. |
| 1.4.3, 1.4.11, 2.4.7 | Controls use native theme brushes and keyboard focus indicators. The sidebar uses a theme-specific logo and a text label in Windows contrast mode. |
| 1.4.4, 1.4.10, 2.4.11 | The sidebar collapses at narrow widths. Action rows and workspace titles wrap. RateCard scrolls horizontally for additional columns and keeps headings visible when scrolling rows vertically. |
| 2.1.1, 2.4.1, 2.4.3 | F6 enters the workspace and dismisses the sidebar overlay. Work-item, revision, and contractor selectors regain focus when rebuilt. Breadcrumb navigation respects unsaved edits. |
| 2.5.8 | Shared workspace command buttons have a 32-DIP minimum height. Menu and navigation items use native sizing. |
| 3.3.1, 3.3.2, 3.3.3, 4.1.3 | Required names are marked in UI Automation. Invalid required-name submissions return focus to the field and display inline guidance. Measurement diagnostics and repeated command errors are announced through the status region. |

**Appearance** Settings offers System, Light and Dark. System is the default. Windows contrast themes take priority. [Windows theme detection](https://learn.microsoft.com/windows/apps/desktop/modernize/ui/apply-windows-themes) · [Windows contrast themes](https://learn.microsoft.com/windows/apps/design/accessibility/high-contrast-themes)

## Verification and open checks

Local Windows UI Automation covered menus at a 430-pixel window width, the adaptive sidebar, F6, breadcrumb navigation and both outcomes of its unsaved-edit prompt, required project-name validation, work-item focus, list names, RateCard scrolling and sorting, and switching Light, Dark and System. An isolated run without the catalogue verified the recovery message and continued access to saved agreement rates. See the [roadmap evidence](roadmap.md#evidence) for build and integration-test results.

WCAG 2.2 AA conformance remains unverified. Outstanding checks include full keyboard-only and Narrator walkthroughs, Windows contrast themes, contrast measurements, text and display scaling, revision and contractor focus, target sizes, and exported reports. [Windows accessibility testing](https://learn.microsoft.com/windows/apps/design/accessibility/accessibility-testing)
