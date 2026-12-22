# ADR 0033: Market rates kept apart from the PWD schedule

Status: accepted, December 2026.

## Context

Interior finishing is priced from the market, not the PWD schedule of rates, and mostly as labour only.

## Decision

- The menu separates **PWD rates** (the existing rate card) from **Market rates**.
- Each market item carries a specification, scope of work, exclusions, source and rate type (labour only or with material).
- The rate is held in the unit the trade quotes (sq ft, running ft or each) and converted to m², m or each for measurement.
- A researched starting list ships with the app, marked indicative. A company's changes and additions are kept in
  `market-rates.json` in its company folder.
- Adding a market item to an estimate or agreement copies the rate and records the date, so later rate changes do not alter it.

## Consequences

The shipped figures come from web price guides ([research](../research/interior-finishing-rates.md)) and must be confirmed
locally. Their redistribution terms are unverified; review before public release.
