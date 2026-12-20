# ADR 0025 Test coverage tool

Accepted (2026-12-20). Use `coverlet.collector` 10.1.1 in the test project to measure line and branch coverage locally and in CI.

## Context

The roadmap and the sign-off checklist asked whether to add a coverage tool. The suite has 678 tests but no coverage figure, so gaps in domain and calculation code were found only by review.

## Decision

- Add `coverlet.collector` (MIT, read from its NuGet metadata) to `tests/Esti.Infrastructure.Tests` with `PrivateAssets="all"`. It is a test-time collector. It is not referenced by any shipped project, so it does not enter the installer, the SBOM or the notices file.
- Run it with `dotnet test tests/Esti.Infrastructure.Tests --collect:"XPlat Code Coverage" --results-directory artifacts/coverage`. The Cobertura XML lands under the ignored `artifacts/` folder.
- Treat the figures as information for review. Do not set a percentage gate yet. WinUI windows are exercised through the running app, not unit tests, so they are not in the measured assemblies.

## Baseline (2026-12-20)

Line coverage 91.8% and branch coverage 75.9% across `Esti.Domain`, `Esti.Application` and `Esti.Infrastructure` (Domain 94.5% lines, Application 92.9%, Infrastructure 88.4%).

## Consequences

- `Directory.Packages.props` and the test project lock file change in the same commit.
- Revisit a minimum line-coverage gate for `Esti.Domain` once the baseline is stable across several releases.
