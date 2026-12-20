# Development practices

## Do’s and don’ts

| Do | Avoid |
| --- | --- |
| Start with a roadmap item, read its sources and define a small user-verifiable outcome. | Building unrelated features or adding placeholder frameworks for later phases. |
| Keep WPF and WinUI presentation code, application contracts, domain rules and SQLite adapters in their respective layers. | Putting SQL, parser types or authoritative arithmetic in views and view models. |
| Preserve working files, old schemas, stable IDs and normal application entry points. | Deleting user data, replacing an existing workbook silently, or inventing an upgrade when compatibility is uncertain. |
| Use transactions, pinned versions, decimal money, explicit units and versioned calculation policies. | Floating-point currency, implicit rounding, silently converted blanks or unpriced items shown as zero. |
| Show data provenance, actionable diagnostics and the state of incomplete results. | Reconstructing approved values from mutable library rates or allowing stale results to reach final reports. |
| Use bounded parsers and preview imports. Verify format, rights and limits, then commit atomically. | Executing untrusted macros or expressions, bundling unauthorised SOR material or exposing sensitive fixture data. |
| Preserve keyboard editing conventions, status feedback and accessible focus. | Blocking the dispatcher on large input or using color alone to communicate errors. |
| Test persistence and calculation regressions through supported entry points. Record actual evidence. | Marking an item complete based solely on source inspection, a generated artifact or a benchmark target. |
| Record consequential decisions and update the owning document. | Treating proposed defaults as approved, copying the same normative requirement into several files or rewriting historical sources. |
| Review exact dependency versions, native binaries and licences before adding them. | Quietly introducing a new runtime dependency, sharing mechanism or paid service into the offline core. |

## Development workflow

Use short-lived topic branches and imperative commit subjects. Keep structural moves separate from behavioural changes where practical. Apply [.editorconfig](../.editorconfig) to new edits. The [build and release guide](release/build-and-release.md) owns versioning and packaging.

1. Read [AGENTS.md](../AGENTS.md), the [roadmap](roadmap.md), its linked documentation and relevant decisions. Inspect the working tree and identify the earliest unblocked deliverable in scope.
2. Identify the normal entry point, data ownership, failure behavior, backward compatibility and verification. Record a new decision only when it changes a persistent boundary, architecture, dependency or policy.
3. Implement the smallest complete slice across domain, storage and UI as required. Keep user data and files discoverable and recoverable. Use synthetic fixtures.
4. On Windows run locked restore, Release build and tests using the pinned SDK in [global.json](../global.json). Use the affected manual or UI Automation workflow where appropriate. For performance or packaging claims, run the corresponding measured gate.
5. Update the owning document, migration details or user guide where behavior changed. Mark the roadmap item complete only with evidence, and state any unverified scope.

From the repository root run these commands:

```powershell
dotnet restore --locked-mode
dotnet build -c Release --no-restore
dotnet test -c Release --no-build
```

For coverage, run `dotnet test tests/Esti.Infrastructure.Tests --collect:"XPlat Code Coverage" --results-directory artifacts/coverage` ([ADR 0025](decisions/0025-test-coverage-tool.md)).

For a locally installed SDK, use its full executable path in place of `dotnet`. Check [Verification and release](quality-release.md) for acceptance criteria.
