# Rebrand handover: ESTI is now ARTO, ESTI-Builder is now COBIT

For whoever works on the desktop suite and on the phone apps. The desktop rebrand is done. This page says what changed, what must not change, and what
each side still has to connect. Decided by the owner on 25 December 2026.

## New names

| Before | Now | What it is |
| --- | --- | --- |
| ESTI | ARTO | Desktop app for the architect's or engineer's office |
| ESTI-Builder | COBIT | Desktop app for the contractor |
| Esti Admin | ARTO Admin | Desktop app that manages a company and serves the office network |
| Esti Takeoff | ARTO Takeoff | Desktop app that measures DXF drawings |
| Esti CAD Kit | ARTO CAD Kit | AutoCAD, BricsCAD and ZWCAD plug-in |

ARTO Admin and ARTO Takeoff have since become part of ARTO ([ADR 0048](decisions/0048-one-arto-app.md)). The table keeps their names for
readers of earlier versions.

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

## Desktop

The names, the phone link and the light Noto Sans design are merged on `main`. One thing is left:

1. **Give COBIT the same connection.** Serve a contractor's company to COBIT on the phone through the existing office
   server: same port, sign-in, fingerprint check and message format. Agree the records with the phone worker first (below).

**Do not reword the server's message `The sign-in has ended`.** ARTO on the phone signs in again when it sees it.

## Phone worker

1. **Change the wording that users see** in ARTO: "Esti Admin" becomes "ARTO on the main PC", and "Esti" becomes "ARTO on the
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
| Which server does COBIT on the phone sign in to? | COBIT on the desktop, serving the contractor's company (**Administration, Network sharing**). |
| What if one PC holds an office company and a contractor's company? | ARTO shares the office's company and COBIT the contractor's. Two at once need two ports, so the phone must let the user enter the port, as ARTO's does. |
| What goes from phone to desktop? | Measured bills and site measurements, in the way ARTO sends a `BILL` record: item references and measured rows, never rates. |
| What goes from desktop to phone? | Agreements with their items and rates, and whether a bill was accepted. |
| Which side wins? | The desktop for rates, agreements and accepted bills. The phone for measurements until the desktop accepts them. |

One bug must be fixed on the phone before COBIT copies the design: a snag closed on an offline phone opens again if the office
replies to it before the next sync. It was reproduced with ARTO's own snag code on 25 December 2026.

## How an update behaves

A new installer finds the installed copy, installs over it in the same folder, adds the new Start menu entry and removes the
old one. A first installation goes to a folder with the new name. Data stays where it is.

COBIT is also a registered trademark of ISACA for its IT governance framework. Consider that before selling under the name.
