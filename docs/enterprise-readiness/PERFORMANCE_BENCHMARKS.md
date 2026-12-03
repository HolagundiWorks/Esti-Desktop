# Performance benchmarks

Before and after the hardening changes, on the reference environment in [the baseline](PERFORMANCE_BASELINE.md).

| Measure | Target | Before | After | Change | Evidence |
| --- | --- | --- | --- | --- | --- |
| Cold start to Projects page | < 3 s | 1,031 ms | 893–1,031 ms¹ | Within target | UI Automation, app log `startup window` |
| Warm start | < 3 s | 632 ms | Unchanged | Within target | UI Automation |
| Routine page navigation | < 200 ms | — | details 61–85 ms, estimates 23 ms, projects 233–548 ms¹ | Within target except first Projects render | App log `page …` first-frame timings |
| Open 500 × 6 measurements page | Usable | Crash, 3.4 GiB | 1.66 s, 361 MiB | Fixed (ER-01) | App log, working set |
| Typing in a large measurement book | < 100 ms | Whole-estimate pricing per key (≈16 ms plus all-item refresh) | One item per key; full pricing after 200 ms pause | Improved (ER-04) | Code path, manual check |
| Excel report, 500 items | — | 1,043 ms | 458 ms | −56 % (ER-06) | Benchmark |
| PDF report, 500 items | — | 278 ms, 1,521 KiB | 261 ms, 760 KiB | −50 % size (ER-07) | Benchmark |
| Save 500 × 6 draft | — | 77 ms | 77–101 ms | Unchanged (noise) | Benchmark |
| Price whole estimate | — | 15.6 ms | 16.9 ms | Unchanged | Benchmark |
| Idle CPU | Near zero | ≈0–1 % | Unchanged | Within target | Process CPU time |
| Working set after start | Stable | 155 MiB | 155–171 MiB | Within range | Process counters |

¹ Ranges include runs taken with the diagnostic log enabled and the window on the second, differently scaled monitor.

## Not yet measured

- Memory over a long session, which needs a scripted soak test.
- Input latency measured inside the app.
- Very large SOR catalogues beyond the bundled 2026-Q1 set.
- Lower-specification reference hardware.

## Reproduce

```powershell
dotnet run --project tools/Esti.Benchmarks -c Release -- --items 500 --rows 6 --bills 20 --runs 5
dotnet run --project tools/Esti.Benchmarks -c Release -- --seed-app artifacts/bench-app --items 500 --rows 6
```

For the second command, copy the WinUI Release output into `artifacts/bench-app` first. Page timings are written to `artifacts/bench-app/Data/logs`.
