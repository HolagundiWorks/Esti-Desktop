# ADR 0001 Native offline baseline and standalone workbooks

**Status** Accepted as the existing implementation baseline  
**Recorded** 1 December 2026  
**Scope** ESTI repository

## Context

ESTI needs a portable Windows desktop workflow with local project ownership and repeatable, recoverable saves. The earlier technical baseline selected WPF and SQLite. The code already implements these choices and supports multiple estimate scopes in each project.

## Decision

Use a modular .NET 10 application with WPF, dependency injection, CommunityToolkit.Mvvm and separate domain/application boundaries. Persist one SQLite database per project as `.esti`. Keep `.estibak` snapshots as SQLite copies that restore to a separate destination. Continue to support schema 1 upgrades with an automatic pre-migration snapshot and refuse unsupported future schemas. Use stable IDs and optimistic edit versions in the existing persistence paths.

## Consequences and verification

Users can reopen and back up projects offline and can work with independent project files. Data migrations require compatibility and recovery tests. The lock and licence inventories describe the current dependencies. The [workbook format](../workbook-format.md) and [verification matrix](../quality-release.md) describe the implemented schema and checks. System-wide resource storage, project writer access and future views of aggregate costs remain [open decisions](README.md).
