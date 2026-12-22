# Release engineering

Use the pinned SDK and PowerShell 7.2 or later. Build the existing WPF installer and WinUI preview using [Build-Installer.ps1](../../packaging/Build-Installer.ps1). Versions come from `Directory.Build.props` and can be overridden at packaging. Versions with a suffix and all WinUI preview artifacts are prerelease candidates.

CI performs locked restore, build, tests and dependency vulnerability checks. The packaging workflow produces review artifacts with the catalogue excluded. It does not publish releases. Source catalogue redistribution requires a separate decision. Review the [readiness checklist](product-readiness-checklist.md) before promotion.

ESTI WinUI and Hospet Zoning Regulations have separate setup and uninstall identities. The companions share the self-contained WinUI runtime and start directly in their tool. Their packages omit the ESTI rate catalogue and CAD Kit. ESTI retains its read-only SOR reference and includes the Hospet calculator in its navigation. The WinUI release continues under the [desktop migration gates](../roadmap.md#winui-3-migration). Use `-CadKitBundle` for an ESTI release that requires the reviewed CAD archive.

Build the ESTI-Builder, Esti Admin and zoning installers with the same NSIS tool and pinned SDK as ESTI.

```powershell
./packaging/Build-Installer.ps1 -MakeNsis $nsis -Product Builder -Output ./artifacts/ESTI-Builder-Setup-x64.exe
./packaging/Build-Installer.ps1 -MakeNsis $nsis -Product Admin -Output ./artifacts/Esti-Admin-Setup-x64.exe
./packaging/Build-Installer.ps1 -MakeNsis $nsis -Product HospetZoning -Output ./artifacts/Hospet-Zoning-Setup-x64.exe
./packaging/Build-Installer.ps1 -MakeNsis $nsis -Product HampiZoning -Output ./artifacts/Hampi-Zoning-Setup-x64.exe
./packaging/Build-Installer.ps1 -MakeNsis $nsis -Product BbmpZoning -Output ./artifacts/BBMP-Zoning-Setup-x64.exe
./packaging/Build-Installer.ps1 -MakeNsis $nsis -Product BelagaviZoning -Output ./artifacts/Belagavi-Zoning-Setup-x64.exe
./packaging/Build-Installer.ps1 -MakeNsis $nsis -Product HubballiZoning -Output ./artifacts/Hubballi-Dharwad-Zoning-Setup-x64.exe
```

From the repository root, use the SDK declared in [global.json](../../global.json) and supply the path to the NSIS compiler. Omit `-WinUIPreview` for the WPF installer. Use `-Portable` in place of `-MakeNsis` for a ZIP. Supply `-CadKitBundle` only for a reviewed companion archive.

```powershell
dotnet restore --locked-mode
dotnet build -c Release --no-restore
dotnet test -c Release --no-build
./packaging/Build-Installer.ps1 -MakeNsis $nsis -WinUIPreview -OmitCatalogue -Output ./artifacts/ESTI-WinUI-Setup-x64.exe
./packaging/Test-ReleaseArtifact.ps1 -Artifact ./artifacts/ESTI-WinUI-Setup-x64.exe
./packaging/Test-Installer.ps1 -Setup ./artifacts/ESTI-WinUI-Setup-x64.exe -WithoutCatalogue -WinUI
```

Build review artifacts from a clean commit. After validating the release version, create an annotated tag matching `v<version>` on that commit.

For signing, use an approved Authenticode identity and Windows SDK SignTool. Sign application binaries before packaging, and sign the final installer and uninstaller in the release process. Recompute the checksum after signing. Verification with [Test-ReleaseArtifact.ps1](../../packaging/Test-ReleaseArtifact.ps1) can require the expected signer thumbprint for an EXE. A ZIP checksum requires a trusted source and does not verify signatures inside the archive. [Microsoft SignTool guidance](https://learn.microsoft.com/windows/win32/seccrypto/signtool)

Keep test evidence for a clean install, same-build repair, cross-version upgrade, rollback, and uninstall with project data verified after each step. The [verification matrix](../quality-release.md) owns platform coverage.

Generate a synthetic, approved workbook with `dotnet run --project tools/Esti.Benchmarks -c Release -- --release-fixture <temporary-file.esti>`. Pass it as `-WorkbookFixture` to the installer smoke test. The test verifies the workbook's SHA-256 after upgrade, repair, uninstall and rollback. Use `-PreviousSetup` with an installer from an earlier build of the same desktop host.
