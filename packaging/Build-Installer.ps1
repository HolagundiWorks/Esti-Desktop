#Requires -Version 7.2
# Release tooling needs PowerShell 7 (pwsh): it uses .NET APIs and ConvertFrom-Json -AsHashtable that Windows PowerShell 5.1 lacks.
param(
    [Parameter(Mandatory = $true, ParameterSetName = "Installer")][string]$MakeNsis,
    [Parameter(Mandatory = $true, ParameterSetName = "Portable")][switch]$Portable,
    [switch]$WinUIPreview,
    [ValidateSet('Esti', 'Builder', 'Zoning', 'HospetZoning', 'HampiZoning', 'BbmpZoning', 'BelagaviZoning', 'HubballiZoning', 'KarnatakaZoning')][string]$Product = 'Esti',
    [Parameter(Mandatory = $true)][string]$Output,
    [string]$Dotnet = "dotnet",
    [ValidatePattern('^\d{1,4}\.\d{1,4}\.\d{1,4}(-[A-Za-z0-9]+(\.[A-Za-z0-9]+)*)?$')][string]$Version,
    [switch]$OmitCatalogue,
    [string[]]$CadKitBundle = @()
)

$ErrorActionPreference = "Stop"
$repo = Split-Path $PSScriptRoot -Parent
if (!$Version) {
    [xml]$settings = Get-Content -LiteralPath (Join-Path $repo "Directory.Build.props") -Raw
    $Version = $settings.Project.PropertyGroup.Version.'#text'
}
$scratch = [IO.Directory]::CreateTempSubdirectory("esti-installer-").FullName
# Everything below runs in this try so the scratch folder (up to about 0.8 GB) is removed even when the build fails.
try {
$publish = Join-Path $scratch "publish"
$build = Join-Path $scratch "build"
$companion = $Product -ne "Esti"
if ($companion -and ($Portable -or $CadKitBundle.Count -gt 0)) {
    throw "Companion releases use separate installers and do not include CAD Kit."
}
# COBIT is a companion installer that still needs the rate card for its own rate lists.
$catalogueOmitted = $OmitCatalogue.IsPresent -or ($companion -and $Product -ne "Builder")
$desktop = if ($WinUIPreview -or $companion) { "Esti.WinUI" } else { "Esti.Desktop" }
$project = Join-Path $repo "src/$desktop/$desktop.csproj"
$cadComponents = @()
$cadHosts = @{}
foreach ($bundle in $CadKitBundle) {
    $file = Get-Item -LiteralPath $bundle
    if ($file.PSIsContainer -or $file.Name -notmatch '^Esti-CAD-Kit-(AutoCAD|BricsCAD|ZWCAD)-([0-9]+\.[0-9]+\.[0-9]+)-bundle\.zip$') {
        throw "Use a host-specific ARTO CAD Kit bundle ZIP from the CAD kit build."
    }
    $cadHost = $Matches[1]
    $cadVersion = $Matches[2]
    if ($cadHosts.ContainsKey($cadHost)) { throw "Only one CAD kit version per host can be bundled." }
    $cadHosts[$cadHost] = $file.Name
    $archive = [IO.Compression.ZipFile]::OpenRead($file.FullName)
    try {
        foreach ($entry in "PackageContents.xml", "Contents/Esti-CAD-Kit.dll", "LICENSE", "THIRD_PARTY_NOTICES.md", "licenses/Apache-2.0.txt") {
            $found = @($archive.Entries | Where-Object { $_.FullName.Replace('\', '/') -ceq $entry })
            if ($found.Count -ne 1 -or $found[0].Length -eq 0) { throw "$($file.Name) has a missing or invalid $entry." }
        }
    } finally { $archive.Dispose() }
    $destination = Join-Path $publish "CAD-KIT"
    New-Item -Path $destination -ItemType Directory -Force | Out-Null
    Copy-Item -LiteralPath $file.FullName -Destination $destination
    $hash = (Get-FileHash -LiteralPath (Join-Path $destination $file.Name) -Algorithm SHA256).Hash.ToLowerInvariant()
    $cadComponents += @{ type = "application"; name = "ARTO CAD Kit ($cadHost)"; version = $cadVersion
        hashes = @(@{ alg = "SHA-256"; content = $hash })
        licenses = @(@{ expression = "MIT AND Apache-2.0" }) }
}
& $Dotnet publish $project -c Release -r win-x64 --self-contained true --artifacts-path $build -o $publish -p:EstiInstaller=true -p:RestoreLockedMode=true "-p:Version=$Version" "-p:EstiOmitCatalogue=$catalogueOmitted" "-p:EstiInstallerProduct=$Product"
if ($LASTEXITCODE -ne 0) { throw "Windows publish failed." }
if ($cadComponents.Count -gt 0) {
    Copy-Item -LiteralPath (Join-Path $repo "docs/cad-kit-takeoff-plan.md") -Destination (Join-Path $publish "CAD-KIT/README.md")
}
if ($WinUIPreview -or $companion) {
    foreach ($file in "Esti.WinUI.pri", "App.xbf", "ProjectWindow.xbf") {
        if (!(Test-Path -LiteralPath (Join-Path $publish $file))) { throw "WinUI publish is missing $file." }
    }
}

foreach ($notice in "LICENSE", "NOTICE", "THIRD-PARTY-NOTICES.md") {
    Copy-Item -LiteralPath (Join-Path $repo $notice) -Destination $publish
}
Copy-Item -LiteralPath (Join-Path $repo "src/Esti.UI.Carbon/Fonts/OFL.txt") -Destination (Join-Path $publish "Noto-Sans-OFL.txt")
if ($companion) {
    $mode = switch ($Product) {
        "Builder" { "builder.mode" }
        "Zoning" { "zoning.mode" }
        "HospetZoning" { "hospet-zoning.mode" }
        "HampiZoning" { "hampi-zoning.mode" }
        "BbmpZoning" { "bbmp-zoning.mode" }
        "BelagaviZoning" { "belagavi-zoning.mode" }
        "HubballiZoning" { "hubballi-zoning.mode" }
        "KarnatakaZoning" { "karnataka-zoning.mode" }
    }
    New-Item -Path (Join-Path $publish $mode) -ItemType File | Out-Null
}
$channel = if ($Version.Contains("-") -or $WinUIPreview -or $companion) { "prerelease" } else { "stable" }
@{ version = $Version; channel = $channel; runtime = "win-x64"; application = $(if ($companion) { $Product } else { $desktop })
    includesCatalogue = -not $catalogueOmitted } |
    ConvertTo-Json | Set-Content -LiteralPath (Join-Path $publish "release.json") -Encoding utf8

$assetsFile = Get-ChildItem -LiteralPath $build -Filter project.assets.json -Recurse |
    Where-Object { $_.Directory.Name -eq $desktop } | Select-Object -First 1
if (-not $assetsFile) { throw "Could not locate the desktop restore assets." }
$assets = Get-Content -LiteralPath $assetsFile.FullName -Raw | ConvertFrom-Json -AsHashtable
$target = $assets.targets.GetEnumerator() | Where-Object { $_.Key.EndsWith("/win-x64") } | Select-Object -First 1
if (-not $target) { throw "Could not locate the win-x64 dependency graph." }
$components = @(
    foreach ($dependency in ($target.Value.Keys | Sort-Object)) {
        $library = $assets.libraries[$dependency]
        if ($library.type -ne "package") { continue }
        $name,$packageVersion = $dependency.Split("/")
        $component = @{ type = "library"; name = $name; version = $packageVersion; purl = "pkg:nuget/$name@$packageVersion" }
        foreach ($folder in $assets.packageFolders.Keys) {
            $package = Join-Path $folder $library.path
            $nuspec = Get-ChildItem -LiteralPath $package -Filter "*.nuspec" -ErrorAction SilentlyContinue | Select-Object -First 1
            if (-not $nuspec) { continue }
            [xml]$metadata = Get-Content -LiteralPath $nuspec.FullName -Raw
            $declared = $metadata.package.metadata.license
            if ($declared.type -eq "expression") { $component.licenses = @(@{ expression = $declared.'#text' }) }
            if ($declared.type -eq "file") {
                $component.licenses = @(@{ license = @{ name = "See bundled package licence $($declared.'#text')" } })
            }
            if (!$declared -and $metadata.package.metadata.licenseUrl) {
                $component.licenses = @(@{ license = @{ name = "Publisher-declared licence URL"; url = [string]$metadata.package.metadata.licenseUrl } })
            }
            $notices = Get-ChildItem -LiteralPath $package -File | Where-Object { $_.Name -match '^(LICENSE|NOTICE|COPYING|THIRD.?PARTY)' }
            if ($notices) {
                $noticePath = Join-Path $publish "licenses/$name-$packageVersion"
                New-Item -Path $noticePath -ItemType Directory -Force | Out-Null
                foreach ($file in $notices) { Copy-Item -LiteralPath $file.FullName -Destination $noticePath }
            }
            break
        }
        $component
    }
)
@{ bomFormat = "CycloneDX"; specVersion = "1.6"; version = 1; components = @($components) + $cadComponents } |
    ConvertTo-Json -Depth 8 | Set-Content -Encoding utf8 (Join-Path $publish "sbom.cdx.json")

$setup = [IO.Path]::GetFullPath($Output)
New-Item -ItemType Directory -Path (Split-Path $setup -Parent) -Force | Out-Null
function Write-ReleaseChecksum {
    $hash = (Get-FileHash -LiteralPath $setup -Algorithm SHA256).Hash.ToLowerInvariant()
    Set-Content -LiteralPath "$setup.sha256" -Value "$hash  $([IO.Path]::GetFileName($setup))" -Encoding ascii
}
if ($Portable) {
    if ([IO.Path]::GetExtension($setup) -ne ".zip") { throw "Portable output must have a .zip extension." }
    New-Item -Path (Join-Path $publish "ESTI.portable") -ItemType File | Out-Null
    $archive = Join-Path $scratch "ARTO-Portable.zip"
    [IO.Compression.ZipFile]::CreateFromDirectory($publish, $archive)
    Move-Item -LiteralPath $archive -Destination $setup -Force
    Write-ReleaseChecksum
    Write-Output $setup
    return
}

$uninstall = Join-Path $scratch "uninstall-files.nsh"
$paths = Get-ChildItem -LiteralPath $publish -File -Recurse
$commands = foreach ($file in $paths) {
    $relative = [IO.Path]::GetRelativePath($publish, $file.FullName)
    if ($relative -match '["$\r\n]') { throw "Unsupported installer path $relative." }
    '  Delete "$INSTDIR\' + $relative + '"'
}
$commands += foreach ($folder in Get-ChildItem -LiteralPath $publish -Directory -Recurse | Sort-Object { $_.FullName.Length } -Descending) {
    '  RMDir "$INSTDIR\' + [IO.Path]::GetRelativePath($publish, $folder.FullName) + '"'
}
Set-Content -LiteralPath $uninstall -Value $commands -Encoding utf8
$fileVersion = ($Version -split "-", 2)[0] + ".0"
$nsisArguments = @("/DPAYLOAD=$publish", "/DSETUP=$setup", "/DFILES=$uninstall", "/DAPPVERSION=$Version", "/DFILEVERSION=$fileVersion")
if ($Product -eq "Builder") { $nsisArguments += "/DBUILDER=1" }
elseif ($Product -eq "HospetZoning") { $nsisArguments += "/DHOSPETZONING=1" }
elseif ($Product -eq "HampiZoning") { $nsisArguments += "/DHAMPIZONING=1" }
elseif ($Product -eq "BbmpZoning") { $nsisArguments += "/DBBMPZONING=1" }
elseif ($Product -eq "BelagaviZoning") { $nsisArguments += "/DBELAGAVIZONING=1" }
elseif ($Product -eq "HubballiZoning") { $nsisArguments += "/DHUBBALLIZONING=1" }
elseif ($Product -eq "KarnatakaZoning") { $nsisArguments += "/DKARNATAKAZONING=1" }
elseif ($Product -eq "Zoning") { $nsisArguments += "/DZONING=1" }
elseif ($WinUIPreview) { $nsisArguments += "/DWINUI=1" }
$nsisArguments += Join-Path $PSScriptRoot "Esti.nsi"
& $MakeNsis @nsisArguments
if ($LASTEXITCODE -ne 0) { throw "NSIS compilation failed." }
Write-ReleaseChecksum
Write-Output $setup
} finally {
    # A locked file must not fail a finished build, so only warn.
    try { Remove-Item -LiteralPath $scratch -Recurse -Force -ErrorAction Stop }
    catch { Write-Warning "Could not remove the build folder ${scratch}: $($_.Exception.Message)" }
}
