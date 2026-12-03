# Release engineering

Use the pinned SDK and PowerShell 7.2 or later. Build the existing WPF installer and WinUI preview using [Build-Installer.ps1](../installer/Build-Installer.ps1). Versions come from `Directory.Build.props` and can be overridden at packaging. Versions with a suffix and all WinUI preview artifacts are prerelease candidates.

CI performs locked restore, build, tests and dependency vulnerability checks. The packaging workflow produces review artifacts with the catalogue excluded. It does not publish releases. Source catalogue redistribution requires a separate decision. Review the [readiness checklist](PRODUCT_READINESS_CHECKLIST.md) before promotion.

For signing, use an approved Authenticode identity and Windows SDK SignTool. Sign application binaries before packaging, and sign the final installer and uninstaller in the release process. Recompute the checksum after signing. Verification with [Test-ReleaseArtifact.ps1](../installer/Test-ReleaseArtifact.ps1) can require the expected signer thumbprint for an EXE. A ZIP checksum requires a trusted source and does not verify signatures inside the archive. [Microsoft SignTool guidance](https://learn.microsoft.com/windows/win32/seccrypto/signtool)

Keep test evidence for a clean install, same-build repair, cross-version upgrade, rollback, and uninstall with project data verified after each step. The [verification matrix](quality-release.md) owns platform coverage.
