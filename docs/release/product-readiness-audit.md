# ESTI product readiness audit

## Baseline and plan

Reviewed on 2026-12-03 against the Windows repository, locked package graphs, current docs and hardening evidence. The Apache-2.0 open-source policy takes precedence over optional commercial entitlement requirements. The production desktop remains WPF and WinUI remains a separately testable preview under ADR 0009.

| Area | Existing baseline | Priority and work |
| --- | --- | --- |
| Installation | Per-user NSIS installer, silent install and removal, portable ZIP, WPF smoke test | P1. Repair and upgrade checks, file association, version metadata, supported architecture and artifact verification |
| Licensing and privacy | Apache-2.0 LICENSE, notice, third-party notices and CycloneDX package list | P1. Offline compliance panel, dependency declarations, review native redistribution, privacy and security policy |
| Lifecycle | Native start, recent projects, preferences, crash log | P1. About, build version, release notes, help and diagnostic export. P2. Recovery and first-run guidance |
| Documentation | Maintained manual, workflow guides, installation notes and historical references | P1. One authoritative docs index, offline help, quick start and support runbooks |
| Branding | Supplied marks and icons, IBM Plex, Carbon and existing NSIS icons | P2. Document actual assets and apply them to lifecycle surfaces |
| Recovery | Transactional SQLite, optimistic writes, pre-migration backup, manual restore and immutable issues | P1. Add a bounded automatic recovery copy and test preservation. Keep autosave separate from accepted financial records |
| Support | Repository and bounded local diagnostics | P1. Support and vulnerability reporting routes, minimal reviewable diagnostic bundle |
| Engineering | Locked restore, CI tests, package vulnerability query, NSIS/ZIP automation | P1. Versioned draft artifacts, checksums, dependency inventory, fail-closed release checks |

Sequence: verify the baseline and distribution boundary, implement local support surfaces, validate the install and recovery lifecycle, and record outstanding release gates. See the [release checklist](product-readiness-checklist.md).

## External gates

Publisher identity and trademark terms, catalogue redistribution, native dependency redistribution, a code-signing identity and public release approval require maintainers' decisions. No configuration in this work grants any of those rights. Stable promotion also requires the wider platform and app parity checks in the [roadmap](../roadmap.md).

## Implementation and local evidence

| Area | Verified locally | Remaining release work |
| --- | --- | --- |
| Installation | Silent WPF install, startup, file repair, removal and preservation of a synthetic file. Version transitions between two packages built from this checkout exercised upgrade and uninstall/reinstall rollback. | Test interactive install, shortcut and Explorer association in a clean user profile. Exercise upgrades from earlier shipped binaries with real-format synthetic workbooks. |
| Compliance | Reviewed the generated inventory, including 31 installer components and 33 WinUI components. Each WinUI NuGet entry declares licence metadata. The NuGet vulnerability query found no advisories in its configured source. | Review runtime and native redistribution separately. Announce support, trademarks and signing identity after approval. |
| Lifecycle and help | WinUI portable smoke checked About, Quick start and existing navigation. The ZIP contains all 13 help topics. | Test all topics with keyboard and screen reader. Add a branded splash and complete guided onboarding if required for promotion. Bring release help to the production entry point through the WinUI parity gate. |
| Recovery | Regression test verified replacement with committed workbook data and preservation of the previous checkpoint on copy failure. | Decide how to save and restore unfinished editor drafts. Extend recovery checks to process interruption and multiple app instances. |
| Support and engineering | Added local diagnostics, contribution and security guidance, versioned release metadata, checksums, and a manual packaging workflow. Verified local installer and WinUI ZIP hashes. | Verify diagnostic export and support routes in the release environment. Run hosted packaging, trusted signing and platform coverage. Automated updating and a public product wiki remain open. |

The packages are unsigned review artifacts. The WPF installer was built without the source catalogue. The local WinUI smoke ZIP includes the catalogue for existing RateCard tests and is for local testing only.
