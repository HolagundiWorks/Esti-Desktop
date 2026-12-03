# Release readiness checklist

Status as of branch `hardening/enterprise-readiness`. Verified means run in this audit with the result shown in the [testing report](TESTING_REPORT.md).

| Gate | Status | Evidence or action |
| --- | --- | --- |
| Release build with zero warnings (warnings are errors) | Verified | `dotnet build -c Release` |
| All automated tests pass | Verified | 119 of 119 |
| No known-vulnerable dependencies | Verified | `dotnet list package --vulnerable`; CI gate |
| Locked restore | In CI | `dotnet restore --locked-mode` |
| No critical or high security findings open | Verified | [Security audit](SECURITY_AUDIT.md) |
| No open P0 or P1 issues | Verified | [Issue register](ISSUE_REGISTER.md): ER-01 to ER-03 fixed |
| Existing workbooks open and upgrade with backup | Verified | Upgrade tests for schemas 1–8 |
| Crash and diagnostics handling | Verified | ER-02 |
| Cold start under 3 s | Verified | 0.63–1.03 s |
| Large estimate usable | Verified | 500 × 6 in 1.66 s |
| Installer build, install, reinstall and uninstall | Verified locally | WPF package with PowerShell 7.6.9 and NSIS 3.11. Cross-version upgrade remains open. |
| Portable WinUI package smoke test | Verified locally | Extracted ZIP passed startup and navigation checks. Relocation remains open. |
| SBOM generated | Verified locally | 31 installer and 33 WinUI package entries. |
| Release checksums | Verified locally | See the [final report](FINAL_ENTERPRISE_READINESS_REPORT.md). |
| Code signing | **Open** | ER-18: needs a certificate |
| SOR catalogue redistribution rights | **Open** | D-05 / ER-21 |
| WinUI replaces WPF | **Not yet** | ADR 0009 gates: feature parity (grid keyboard entry, drawings), accessibility review, relocation tests |
| Build and fixture directories excluded | Verified by design | The packages include the supplied catalogue CSVs. Their redistribution rights remain open. |
