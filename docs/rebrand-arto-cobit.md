# Rebrand handover: ESTI is now ARTO, ESTI-Builder is now COBIT

For whoever works on the desktop suite and on the phone apps. The desktop rebrand is done on branch
`claude/project-thread-bwir8q` of `HolagundiWorks/Esti-Desktop`. This page says what changed, what must not change, and what
each side still has to connect. Decided by the owner on 25 December 2026.

## New names

| Before | Now | What it is |
| --- | --- | --- |
| ESTI | ARTO | Desktop app for the architect's or engineer's office |
| ESTI-Builder | COBIT | Desktop app for the contractor |
| Esti Admin | ARTO Admin | Desktop app that manages a company and serves the office network |
| Esti Takeoff | ARTO Takeoff | Desktop app that measures DXF drawings |
| Esti CAD Kit | ARTO CAD Kit | AutoCAD, BricsCAD and ZWCAD plug-in |

The phone apps ARTO (`local.arto`) and COBIT (`local.cobit`) keep their names, so each name now covers a desktop app and a
phone app. Write "on the desktop" or "on the phone" where it matters. The owner named ESTI and ESTI-Builder; the other three
rows follow from that.

The desktop apps use the wordmarks and icons of the phone apps. They are in `assets/brand`.

## What stays the same

Do not rename these. Installed copies, saved work or the sync depend on them.

| Kept | Why |
| --- | --- |
| Office protocol: TCP 47510, TLS, the message format, every command name | Any change cuts off PCs and phones that are not updated at the same moment. |
| Server certificate `CN=Esti Admin`, `server-certificate.dat`, TLS host name `Esti Admin` | Each PC and phone has confirmed this certificate's fingerprint. |
| File types `.esti`, `.estibak`, `.estipkg`, `.estires`, `.estiasm`, `.estitender`, `.estibid`, `.estiwork`, `.estibill`, `.esti-push.csv` | Existing files must open, and offices exchange them. |
| Format marks inside files: `esti-signed-1`, `esti-tender-1`, `esti-bid-1`, `esti-additional-work-1`, `esti-running-bill-1`, and the SQLite application ID | Checked when a file is opened. |
| Data folders `%LOCALAPPDATA%\ESTI` and `\ESTI-Builder`, `Documents\ESTI Projects` and `\ESTI-Builder Projects`, `Esti Takeoff Data`, the marker `ESTI.portable` | A new name would open an empty company. |
| Installer keys (`ESTI`, `HolagundiWorks.EstiBuilder` and the others), file type IDs, program files `Esti.*.exe` | An update must find the installed copy. |
| Daily backup files, `ESTI company daily …zip` | Older backups are found and thinned out by this name. |
| In CAD: commands `ESTITAKEOFF` and `ESTIPUSH`, layers `ESTI-…`, `Esti-CAD-Kit.dll` and its bundle, `%APPDATA%` settings folders | Drawings, scripts and saved settings use them. |
| The stored formula text `Esti CAD Kit area × count` | Saved in estimates. |
| Code names: `Esti.*` projects and namespaces, resource keys such as `EstiBackground`, the `Esti-Desktop` repository | Not seen by users. Renaming them would conflict with all work in progress. |
| On the phone: package names, provider names `local.arto.handover` and `local.cobit.bills`, the store `esti`, record IDs starting `esti-`, the `"site": 2` file format | Updates, saved data and exchanged files depend on them. |

**The web version over IP stays as it is.** This is **Use on a PC** in the phone apps: HTTPS on the same Wi-Fi with a six-digit
code, from port 8070 for ARTO and 8080 to 8089 for COBIT. Neither the pages nor the ports change.

## Desktop worker

1. **Commit your open work, then merge the rebrand branch into it.** The Esti folder had changes that are not on GitHub,
   including `OfficeServer.cs`, `OfficeClient.cs`, `OfficeNetwork.cs`, `ProjectWindow.cs` and `ProjectWindow.Builder.cs`. The
   rebrand changes only wording on most lines, so where both changed a line, keep your code and use the new name in the text.
2. **Use the new names in text you have added** that is not on GitHub yet: `OfficeRecords.cs`, `ProjectAccess.cs`,
   `OfficeLog.cs` and `ProjectWindow.Records.cs`.
3. **Bring in the desktop half of the phone sync.** ARTO on the phone already sends `site-projects` and `site-sync`. No C# file
   under `src` in the Esti folder contained either when checked on 25 December. A project note says that half is in a separate
   working copy.
4. **Give COBIT the same connection.** Serve a contractor's company to COBIT on the phone through the existing office
   server: same port, sign-in, fingerprint check and message format. Agree the records with the phone worker first (below).
5. **Do not reword the server's message `The sign-in has ended`.** ARTO on the phone signs in again when it sees it.

## Phone worker

1. **Change the wording that users see** in ARTO: "Esti Admin" becomes "ARTO Admin", and "Esti" becomes "ARTO on the
   desktop" or "the office". It is in `EstiPage.java`, `EstiLink.java` and `Esti.java`; check the other screens that link to
   them. Class names and stored keys stay.
2. **Connect COBIT on the phone to COBIT on the desktop.** COBIT has no office connection today. ARTO's `EstiLink.java`
   already speaks the protocol and can be carried over: fingerprint check, `signin`, then one request for each connection.
3. **Leave the exchange between the two phone apps alone.** COBIT sends a rate list as a `"site": 2` file, and ARTO measures
   against it and sends it back. That works without the desktop.

## To agree before connecting COBIT

These are proposals, not decisions.

| Question | Proposal |
| --- | --- |
| Which server does COBIT on the phone sign in to? | ARTO Admin, serving the contractor's company (**Manage the COBIT company**). |
| What if one PC holds an office company and a contractor's company? | ARTO Admin shares the company it has open. Two at once need two ports, so the phone must let the user enter the port, as ARTO's does. |
| What goes from phone to desktop? | Measured bills and site measurements, in the way ARTO sends a `BILL` record: item references and measured rows, never rates. |
| What goes from desktop to phone? | Agreements with their items and rates, and whether a bill was accepted. |
| Which side wins? | The desktop for rates, agreements and accepted bills. The phone for measurements until the desktop accepts them. |

One suspected bug should be settled before COBIT copies the design: if a snag is closed on an offline phone and the office
answers it meanwhile, the next sync may open it again on the phone. It was found by reading the code and has not been tested.

## How an update behaves

A new installer finds the installed copy, installs over it in the same folder, adds the new Start menu entry and removes the
old one. A first installation goes to a folder with the new name. Data stays where it is.

COBIT is also a registered trademark of ISACA for its IT governance framework. Consider that before selling under the name.
