# ADR 0048: Administration and drawing takeoff inside ARTO

Status: accepted (the owner asked for it on 25 December 2026). It replaces [ADR 0042](0042-esti-takeoff-app.md) and the separate application of [ADR 0040](0040-connector-app-and-storage-modes.md). Their other choices stay.

## Context

ARTO Admin managed the company and ARTO Takeoff measured DXF drawings, each with its own installer. An office needed three applications for one job, and a contractor needed ARTO Admin beside COBIT.

## Options

1. Keep the applications and start one from the other. This leaves three installers and versions that can differ.
2. Put both into ARTO. This is the choice.
3. Draw the takeoff inside an ARTO page. The CAD layout needs the whole window, and an estimate is easier to follow beside the drawing.

## Decision

- **Administration** is a tab of ARTO: database and backups, users and sign-in, network sharing, and new, back up and restore company. When sign-in is on, only an administrator sees it. Every command checks the role again.
- The company profile, clients and contractors are edited under **Company** by a manager or above. Before, only an administrator could, in ARTO Admin. A PC that takes its records from the office server still shows them only.
- COBIT has the same tab. Without ARTO Admin it would have no way to manage its company.
- Sharing and the daily backup run while the company is open in ARTO or COBIT. Closing the window or changing company while sharing is on asks first.
- **Drawing takeoff** opens in its own window from **Project, Quantities** or an estimate's measurements, always on the open project. It keeps the CAD layout and the dark drawing area. It opens only when there are no unsaved changes, and it closes with its project. Both windows save through the same version check, so neither overwrites the other.
- The ARTO installer removes ARTO Admin and ARTO Takeoff with their own uninstallers. Those leave all company data.

## Consequences

- The PC that shares the company must keep ARTO open, and Windows Firewall can ask again, because the program is a different one.
- Two ARTO windows on one PC cannot share on the same port. The second one says so on its sharing page.
- The Windows service of ADR 0040 matters more, because ARTO is closed more often than ARTO Admin was. It stays on the roadmap as N4.
- The COBIT installer does not remove ARTO Admin, because an ARTO on the same PC may still be an earlier version.
- The list of last used drawings moves to the ARTO data folder. The old list is read until a drawing is attached.
- The certificate name `Esti Admin` and the network protocol stay, so connected PCs and phones keep working.

## Verification

See the [roadmap evidence](../roadmap.md#evidence).
