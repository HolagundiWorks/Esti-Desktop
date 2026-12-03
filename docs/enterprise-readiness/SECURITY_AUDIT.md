# Security audit

The audit used the OWASP desktop application checklist, CWE categories and NIST SSDF practices, scoped to the [threat model](THREAT_MODEL.md).

| Check | Method | Result |
| --- | --- | --- |
| SQL injection (CWE-89) | Searched every interpolated SQL string | Only compile-time table and column names and constants are interpolated; all values are parameters. No issue. |
| Command injection (CWE-78) | Searched process launches | One `Process.Start` opens a report the user just saved, via the shell. No user-controlled arguments. |
| Path traversal (CWE-22) | Reviewed package restore, logo storage and exports | Fixed package entries; logo names validated as bare file names; exports go to picker paths. No issue. |
| Unsafe deserialisation (CWE-502) | Reviewed all `JsonSerializer` use | System.Text.Json into sealed records, without polymorphic type handling. Null and malformed payloads now rejected (ER-08). |
| Input validation (CWE-20) | Reviewed import limits | Size and format limits on every import (see threat model). |
| Formula injection (CWE-1236) | Reviewed CSV and Excel writers | CSV prefixes `= + - @`; Excel stores text as text. Covered by tests. |
| Hardcoded secrets (CWE-798) | Pattern scan for keys, tokens, passwords and private keys | None found. |
| Sensitive data in logs (CWE-532) | Reviewed the new diagnostic log | No project content logged; user profile path masked; 7 × 1 MiB cap. Covered by tests. |
| Unsafe temporary files (CWE-377) | Reviewed temporary file use | Per-operation folders from `CreateTempSubdirectory` or GUID names beside the destination, cleaned in `finally`. |
| Dependency vulnerabilities | `dotnet list package --vulnerable --include-transitive` | None in any project. CI gate added (ER-10). |
| Deprecated dependencies | `dotnet list package --deprecated` | xunit 2.9.3 is legacy (test-only, ER-11). |
| CI token permissions | Reviewed workflow | Set to `contents: read`. |
| Network use | Code review | No runtime network calls. NuGet is used at build time only. |

## Not covered by this audit

- **Static analysis:** no SAST tool such as CodeQL is configured. Recommended as a CI addition.
- **Secret scanning:** the scan was a manual pattern search; enabling GitHub secret scanning is recommended.
- **Fuzzing:** the DXF, PDF and CSV importers have not been fuzzed.
- **Code signing:** no signing is configured (ER-18).
- **Installer security review:** Phase 7 verified local install and uninstall behavior. Code signing and external review remain open.
