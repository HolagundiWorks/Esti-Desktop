# ADR 0051: Bills from the contractor's phone

Status: accepted, December 2026. Owner: the project owner. Extends [ADR 0045](0045-site-records-from-arto.md).

## Problem

A contractor measures bills on the phone and keeps agreements and RA bills in COBIT on the desktop. The two exchanged nothing.

## Options

1. Files sent by hand, as between the two phone apps.
2. A new server or a cloud service.
3. The office server that ARTO on the phone already uses.

## Decision

Option 3. A phone app made from COBIT signs in to COBIT on the desktop, which serves the contractor's company.

- The server, port, requests and records stay as in ADR 0045. The desktop needs no new request.
- The phone receives frozen agreements with their items and rates. It adds one only when the user asks.
- The phone sends a bill as a `BILL` record: item references and measured rows, never rates.
- The desktop decides on rates, agreements and accepted bills. The phone decides on the measurements until the desktop takes the bill. After that the phone refuses changes to it.
- An agreement from the desktop cannot be edited on the phone. A bill for it takes no discount or rounding.
- The password is kept in the phone's encrypted store and is not in its backups.

## Consequences

- The phone rounds each row to two decimals, so its amount can differ slightly. The desktop's amount stands.
- Units that the phone cannot measure are left out of the agreement there and counted on screen.
- Bills go only while the app is open and on Wi-Fi.
- An estimator's phone can read the agreed rates of every project its user may reach, as in ADR 0045.

## Verification

`SiteRecordTests` covers a contractor's own bill. The roadmap's evidence table records the run of the phone's code against the real server and what is still unchecked.
