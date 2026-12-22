# Bug log

One entry per defect: how to reproduce it, its cause, the fix and how the fix was checked. Severity: **S1** ends the app or
loses data, **S2** gives a wrong result or blocks a task, **S3** is cosmetic or an inconvenience.

| ID | Severity | Summary | Status |
| --- | --- | --- | --- |
| B-001 | S1 | ESTI closes without a message after a popup with controls in it | Fixed |

## B-001 · Crash when a popup closes (S1)

**Seen as.** The app disappears with no message and nothing in its own log. Windows records `CoreMessagingXP.dll`,
exception `0xc000027b` (stowed `0x800F1000`). It followed slow exports (the "Exporting…" popup), the first **Apply my
rates** popup, and runs on 20 December.

**Reproduce.** Open a project, **Transmittals**, export to PDF, then export to Excel.

**Cause.** `ShowDialogAsync` wrapped a popup's content in a scroll box while the popup still held it, so one element had two
parents. The process ended when such a popup closed. Every popup with a control as content was affected.

**Fix.** The helper detaches the content before wrapping it (`ProjectWindow.Dialogs.cs`).

**Checked.** Before: the second export crashed every time. After: six exports in a row, and repeated progress and plain
popups, with no crash. There is no automated test, because it needs a running window.
