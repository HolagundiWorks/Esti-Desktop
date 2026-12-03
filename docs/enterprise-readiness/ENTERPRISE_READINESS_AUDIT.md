# Enterprise readiness audit

## Scope

ESTI is an offline Windows estimation application: .NET 10 with a WinUI 3 preview, a WPF baseline, SQLite workbooks, and Excel and PDF reports. The audit covered the whole repository at `baseline/pre-hardening` (`ed77a1c`): six source projects (about 12,400 lines of C# and XAML), 1,535 lines of tests, one CI workflow, NSIS and portable release scripts, and the documentation set.

## Method

1. **Read:** the agent instructions, architecture, decision register, workbook format, release and UX documents.
2. **Measure:** engine baselines with a new harness (`tools/Esti.Benchmarks`), and start-up, idle and large-dataset behaviour of the Release WinUI build.
3. **Review:** risk areas in code (imports, deserialisation, SQL, error handling, layout, reports) and dependencies through NuGet's vulnerability data.
4. **Fix:** in priority order, with regression tests and re-measurement.

## Documents

| Document | Contents |
| --- | --- |
| [Issue register](ISSUE_REGISTER.md) | Every finding with priority, evidence, fix, commit and verification |
| [Implementation plan](IMPLEMENTATION_PLAN.md) | Phases and next steps |
| [Architecture review](ARCHITECTURE_REVIEW.md) | Module boundaries and findings |
| [Security audit](SECURITY_AUDIT.md), [Threat model](THREAT_MODEL.md) | Security checks and threat analysis |
| [Performance baseline](PERFORMANCE_BASELINE.md), [benchmarks](PERFORMANCE_BENCHMARKS.md) | Measurements before and after |
| [UI and UX audit](UI_UX_AUDIT.md) | Interface findings |
| [Dependency and licence audit](DEPENDENCY_AND_LICENSE_AUDIT.md) | Dependency catalogue |
| [Testing report](TESTING_REPORT.md) | What was run and what was not |
| [Data integrity and recovery](DATA_INTEGRITY_AND_RECOVERY.md) | Write paths, damage handling, recovery |
| [Release readiness checklist](RELEASE_READINESS_CHECKLIST.md) | Release gates |
| [Final report](FINAL_ENTERPRISE_READINESS_REPORT.md) | Ratings and conclusion |
