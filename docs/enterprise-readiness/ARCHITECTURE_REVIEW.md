# Architecture review

The intended architecture is described in [Engineering architecture](../architecture.md) and the [decision register](../decisions/README.md). This review compares it with the code at `baseline/pre-hardening`.

## Structure

| Project | Lines (C#, XAML) | Depends on | Role |
| --- | --- | --- | --- |
| Esti.Domain | 1,295 | — | Records, validation, measurement, pricing, billing and calculator engines |
| Esti.Application | 159 | Domain | Workbook, history and resource-library contracts, SOR CSV preview |
| Esti.Infrastructure | 2,836 | Application, Domain | SQLite workbook, office directory, rate card, exports and reports, diagnostics |
| Esti.Desktop | 4,021 | All of the above | WPF release baseline |
| Esti.WinUI | 3,911 | Application, Infrastructure | WinUI 3 preview shell and tool windows |
| Esti.UI.Carbon | 104 | — | WPF resources and fonts |

There are no circular references: Domain references nothing, Application references only Domain, and Infrastructure implements Application's contracts. The calculation engines (`MeasurementCalculator`, `EstimatePricing`, `BillPricing`, `Arithmetic`, `ArchitectCalculator`) are free of UI, SQL and file access, and are tested directly.

## Findings

| Finding | Assessment | Action |
| --- | --- | --- |
| Business logic in the UI | Most rules live in Domain and Infrastructure. Some WinUI page code still composes use cases: building a bill from the measurement book, filling an agreement from an estimate, adding an SOR item from the reference window. | ER-14: extract into application services when the WPF baseline is retired. Not rewritten now, because the logic is short and covered through the services it calls. |
| Large window class | `ProjectWindow` is split into partial files by area (largest 728 lines). It acts as a page controller rather than a god object, but it holds page state such as `SaveEditor` and `hasPendingEdit`. | Accepted for the preview; revisit with view models if the screen count grows. |
| Two presentation layers | WPF baseline and WinUI preview duplicate screens (ADR 0009). | By design until the migration gates pass. New data fields stay compatible with WPF. |
| Composition | WPF uses dependency injection; WinUI creates its adapters directly in `ProjectWindow`. | Acceptable for one window; adopt the WPF composition root if WinUI gains more windows that share services. |
| Error handling | Before: there was no global handler, and a catch-list in `Run` missed calculation errors (ER-02, ER-03). | Fixed: global handlers, logging and a wider `Run`. |
| Resource ownership | SQLite connections are per operation with pooling disabled and disposed via `using`; tool windows close with the main window; the measurement-book timer stops before repricing. | No issue found. |
| Thread safety | Engine calls run on the UI thread except report writing (`Task.Run`); no shared mutable state crosses threads. `DiagnosticLog` is internally locked. | No issue found. |
| Configuration | The data folder rule (portable or `%LOCALAPPDATA%`) is now in one place, `ProjectWindow.DataFolder`. | Consolidated. |
| Dead code | No abandoned implementations found in the WinUI project after the menu, numpad and old row-editor changes; `EditMeasurement` remains in use for formulas and notes. | — |

## Rules to keep it this way

These rules are also in `AGENTS.md`:

- Keep engines in Domain free of UI, SQL and file I/O, and test them directly.
- Read stored JSON through `SqliteProjectWorkbook.Stored<T>`, never with `!`.
- Never size many per-item elements from their own `SizeChanged`. Use one container (ER-01).
- Route user operations through `Run` so failures are reported and logged.
