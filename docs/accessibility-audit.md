# WinUI accessibility audit

**Scope** The WinUI 3 preview shell, navigation, workspace forms, status region, RateCard, and Appearance. Reviewed on 2026-12-02 with the WCAG 2.2 AA criteria and the W3C guidance for non-web software. The production WPF app and exported reports were outside this review. [WCAG 2.2](https://www.w3.org/TR/WCAG22/) · [WCAG2ICT](https://www.w3.org/TR/wcag2ict/)

| Criteria | Finding and change |
| --- | --- |
| 1.3.1 Info and Relationships | Workspace titles now expose heading levels. The workspace has a main landmark, and Appearance exposes the theme choices as one named radio group. |
| 1.4.3 Contrast, 1.4.11 Non-text Contrast | The sidebar logo had a fixed dark backdrop. The brand surface now uses theme resources, with an ESTI text label in Windows contrast mode. WinUI controls retain their native contrast, selection and focus resources. |
| 1.4.4 Resize Text, 1.4.10 Reflow | The command bars used horizontal stacks that could clip at smaller widths. Actions now wrap, the sidebar can collapse, and project references, status messages and headings wrap. The agreement picker can shrink to fit the workspace. |
| 2.1.1 Keyboard, 2.4.1 Bypass Blocks | F6 moves focus directly into the workspace so keyboard users can bypass the menu and sidebar. Theme choices use native radio controls. |
| 2.4.7 Focus Visible, 2.4.11 Focus Not Obscured | Native focus indicators remain in use. Workspace content scrolls independently of the status area. |
| 2.5.8 Target Size | App command buttons now have a 32-DIP minimum height. Native navigation and radio controls retain their standard sizes. |
| 3.3.2 Labels or Instructions, 4.1.2 Name, Role, Value | Settings exposes a named **App theme** group and explains that Windows contrast themes take priority. |
| 4.1.3 Status Messages | Changes to the status text raise a UI Automation live-region event without moving focus. |

**Appearance** Settings offers System, Light and Dark. System is the default and follows Windows app colors while ESTI is open. The choice is stored with local preferences, including portable preferences. WinUI gives Windows contrast themes priority over the selected app appearance. [Windows theme detection](https://learn.microsoft.com/windows/apps/desktop/modernize/ui/apply-windows-themes) · [Windows contrast themes](https://learn.microsoft.com/windows/apps/design/accessibility/high-contrast-themes)

**Verification scope** The preference regression test covers the System default, persistence and independence from recent-project history. The portable smoke test uses UI Automation to find Settings, confirm the default selection, and switch Dark, Light and System. This is a targeted audit. Full keyboard-only walkthroughs, Narrator usability, live Windows theme switching, Windows contrast themes, 200% scaling across every workspace, and report accessibility still need manual verification.
