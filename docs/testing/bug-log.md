# Bug log

One entry per defect: how to reproduce it, its cause, the fix and how the fix was checked. Severity: **S1** ends the app or
loses data, **S2** gives a wrong result or blocks a task, **S3** is cosmetic or an inconvenience.

| ID | Severity | Summary | Status |
| --- | --- | --- | --- |
| B-001 | S1 | ESTI closes without a message after a popup with controls in it | Fixed |
| B-002 | S3 | Large amounts break or are cut off | Fixed |
| B-003 | S3 | Bidder column crushed in the ranking | Fixed |
| B-004 | S3 | Unversioned bids shown as V0 | Fixed |
| B-005 | S3 | Last side-panel item hidden | Fixed |
| B-006 | S2 | ESTI-Builder missing a page | Fixed |
| B-007 | S1 | Damaged bid register stops ESTI-Builder starting | Fixed |
| B-008 | S3 | Suggested file names Windows rejects | Fixed |
| B-009 | S3 | Help shows Markdown symbols | Fixed |
| B-010 | S3 | Help menu item cut off | Fixed |
| B-011 | S3 | ESTI-Builder About says ESTI | Fixed |
| B-012 | S3 | ESTI-Builder missing Project zoning in its menu | Fixed |
| B-013 | S2 | Popup messages cut off mid-sentence | Fixed |
| B-014 | S3 | Amounts broken across lines in estimate tables | Fixed |
| B-015 | S2 | Editing a transmittal showed no party | Fixed |
| B-016 | S2 | Estimates and bills rounded differently | Fixed |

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
## B-002 · Large amounts break or are cut off (S3)

**Reproduce.** Open the demo project, **Tenders** (ranking), or price the demo tender in ESTI-Builder and open the **Bid
register**. **Cause.** Fixed column widths. **Fix.** Ranking and review columns widen to their longest figure; a figure too
long for a list column is drawn smaller. **Checked** on both screens.

## B-003 · Bidder column crushed in the tender ranking (S3)

Showed as two or three letters per line once other columns widened. The column now keeps at least 240 px. **Checked**
with the demo project.

## B-004 · Bids without a version shown as "V0" (S3)

Bid files made before versions existed now show the bidder name only, on screen, in the status line and in the report.

## B-005 · Last side-panel item hidden behind the logo (S3)

**Transmittals** was off screen at the default window size. The logo at the foot of the panel is smaller. **Checked.**

## B-006 · ESTI-Builder had no Level specifications page (S2)

The page was missing from its Projects menu. Added.

## Known limitations

- A version of ESTI older than transmittals drops them if it saves project details ([ADR 0030](../decisions/0030-esti-builder-and-transmittals.md)).

## B-007 · A damaged data file stops ESTI-Builder from starting (S1)

**Reproduce.** Put any invalid text in `bid-register.json` in the data folder and start ESTI-Builder: it closed at once.
**Cause.** The start page read the register without handling a bad file. **Fix.** The page reports the file by name and the
app keeps running. The office directory and contractor rate files now name themselves in the same way instead of showing a
parser message. A damaged file is never overwritten. **Checked** on screen and by `DamagedDataFileTests`.

## B-008 · Suggested export names could be rejected by Windows (S3)

A project code or name holding `/ \ : * ? " < > |` went into the suggested file name. Those characters become `-`.

## B-009 to B-012 · Found by walking every screen (S3)

Help topics showed headings, bold marks and link addresses as typed; they are now plain text. The first help menu item was
cut off and is now **Quick start**. ESTI-Builder's About heading uses its own name. Its dashboard links to Project zoning,
which is now in its Projects menu. **Checked** by opening every screen of both apps with the demo data (52 screens, no
crash and no error in the log).

## B-013 · Popup messages cut off (S2)

**Reproduce.** **Building and levels**, **Edit project datum**: the warning stopped at the popup's edge, so it could not be read
before agreeing. Every popup whose message is plain text was affected. **Fix.** The popup helper wraps the message.
**Checked** on screen.

## B-014 · Amounts broken across lines (S3)

Very large rates and amounts split inside the number in the measurement and pricing tables. A figure too long for its
column is now drawn smaller. **Checked** with the demo estimate.

## B-015 · Editing a transmittal showed no party (S2)

**Reproduce.** **Transmittals**, select a saved one, **Edit transmittal**: **Sent to or received from** was empty, so the party had to
be typed again. **Cause.** The text of an editable list box was set before the box had loaded. **Fix.** The value is set as the
selected item. **Checked** on screen.

## B-016 · Estimates and bills rounded differently (S2)

**Reproduce.** 12.5 m at ₹10.01 was ₹125.12 on the estimate and ₹125.13 on the RA bill. **Fix.** One rule everywhere: a half
paisa rounds up. The estimate option to choose the other rule is removed. Approved revisions keep the amounts they were
approved with; drafts are recalculated. **Checked** by tests.

Still different by design: a tender states quantities to three places, so its total can differ slightly from the estimate.

## Not yet hunted

Zoning calculators, CAD Kit takeoff and linking, reinforcement schedules, rate analysis, the rate creator, editing inside an
RA bill, imports of CSV and package files, and the Gray 10 (light) theme.
