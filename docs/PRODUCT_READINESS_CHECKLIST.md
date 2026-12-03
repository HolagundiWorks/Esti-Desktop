# Product readiness checklist

Use this checklist with the [audit](PRODUCT_READINESS_AUDIT.md) and [release engineering guide](RELEASE_ENGINEERING.md). Update evidence for each build.

- [x] Locked restore, Release build, full local tests (121 passed) and portable UI smoke test on the development machine.
- [ ] Clean installation, repair, cross-version upgrade, uninstall, rollback and data preservation.
- [ ] Open every bundled help topic and verify appearance, keyboard and screen reader navigation.
- [ ] Review the CycloneDX inventory, vulnerability scan, declared licence metadata and native redistributable notices.
- [ ] Confirm rights for any included source catalogue and other optional assets.
- [ ] Verify the release channel, version, checksums, signing identity and Authenticode signatures.
- [ ] Confirm supported Windows platforms and approve stable promotion.

The [audit evidence](PRODUCT_READINESS_AUDIT.md#implementation-and-local-evidence) records the checks completed for each open gate.
