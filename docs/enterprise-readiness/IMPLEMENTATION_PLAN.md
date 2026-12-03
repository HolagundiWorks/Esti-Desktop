# Implementation plan

The work ran in phases on `hardening/enterprise-readiness`, in reviewable commits. Each fix followed the same steps: find the root cause, make the smallest correct change, test it, measure against the baseline, and record it in the [issue register](ISSUE_REGISTER.md).

| Phase | Scope | Status | Commits |
| --- | --- | --- | --- |
| 0 Discovery and baseline | Branch, baseline tag, inventory, engine and UI baselines | Done | `ed77a1c`, tag `baseline/pre-hardening` |
| 1 Audit | Architecture, security, data, performance, UI, dependencies | Done | Register ER-01 to ER-21 |
| 2 Critical stabilisation | ER-01 large-estimate crash, ER-02 diagnostics, ER-03 error capture | Done | `cc01640` |
| 3 Architecture hardening | ER-08 checked payloads; data-folder rule in one place | Done; ER-14 deferred | `bc23b1c`, `cc01640` |
| 4 Performance | ER-04 debounce, ER-06 Excel, ER-07 PDF | Done | `cc01640`, `86ad60a` |
| 5 UI and UX | ER-05 status; ER-12 and spreadsheet keyboard entry open | Partly | `cc01640` |
| 6 Testing and security | Regression tests, vulnerability gate, CI permissions | Done | `bc23b1c`, `19edccd` |
| 7 Production readiness | Local installer and portable builds, smoke checks, and readiness documentation | Local verification complete | `19edccd`, Phase 7 follow-up |

## Next steps, in priority order

1. **Release verification:** test a cross-version installer upgrade and portable relocation. Local smoke checks passed on 2026-12-03.
2. **Catalogue rights:** decide SOR catalogue redistribution (D-05, ER-21).
3. **Grid keyboard entry:** add spreadsheet-style keyboard entry and paste to the WinUI measurement book before it replaces WPF.
4. **Use-case extraction:** move WinUI use-case composition into application services (ER-14).
5. **Security tooling:** add CodeQL and secret scanning to CI.
6. **Code signing:** add signing (ER-18).
7. **Smaller items:** migrate tests to xunit.v3 (ER-11), fix pricing-page number formatting (ER-12), and correct the SOR parent text (ER-13).
