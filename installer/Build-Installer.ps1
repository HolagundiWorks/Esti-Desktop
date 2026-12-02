#Requires -Version 7.2
# Release tooling needs PowerShell 7 (pwsh): it uses .NET APIs and ConvertFrom-Json -AsHashtable that Windows PowerShell 5.1 lacks.
param(
    [Parameter(Mandatory = $true, ParameterSetName = "Installer")][string]$MakeNsis,
    [Parameter(Mandatory = $true, ParameterSetName = "Portable")][switch]$Portable,
    [Parameter(ParameterSetName = "Portable")][switch]$WinUIPreview,
    [Parameter(Mandatory = $true)][string]$Output,
    [string]$Dotnet = "dotnet"
)

$ErrorActionPreference = "Stop"
$repo = Split-Path $PSScriptRoot -Parent
$scratch = [IO.Directory]::CreateTempSubdirectory("esti-installer-").FullName
$publish = Join-Path $scratch "publish"
$build = Join-Path $scratch "build"
$desktop = if ($WinUIPreview) { "Esti.WinUI" } else { "Esti.Desktop" }
$project = Join-Path $repo "src/$desktop/$desktop.csproj"
& $Dotnet publish $project -c Release -r win-x64 --self-contained true --artifacts-path $build -o $publish -p:EstiInstaller=true -p:RestoreLockedMode=true
if ($LASTEXITCODE -ne 0) { throw "Windows publish failed." }
if ($WinUIPreview) {
    foreach ($file in "Esti.WinUI.pri", "App.xbf", "ProjectWindow.xbf") {
        if (!(Test-Path -LiteralPath (Join-Path $publish $file))) { throw "WinUI publish is missing $file." }
    }
}

foreach ($notice in "LICENSE", "NOTICE", "THIRD-PARTY-NOTICES.md") {
    Copy-Item -LiteralPath (Join-Path $repo $notice) -Destination $publish
}
Copy-Item -LiteralPath (Join-Path $repo "src/Esti.UI.Carbon/Fonts/OFL.txt") -Destination (Join-Path $publish "IBM-Plex-OFL.txt")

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
        $name,$version = $dependency.Split("/")
        $component = @{ type = "library"; name = $name; version = $version; purl = "pkg:nuget/$name@$version" }
        foreach ($folder in $assets.packageFolders.Keys) {
            $package = Join-Path $folder $library.path
            $nuspec = Get-ChildItem -LiteralPath $package -Filter "*.nuspec" -ErrorAction SilentlyContinue | Select-Object -First 1
            if (-not $nuspec) { continue }
            [xml]$metadata = Get-Content -LiteralPath $nuspec.FullName -Raw
            $declared = $metadata.package.metadata.license
            if ($declared.type -eq "expression") { $component.licenses = @(@{ expression = $declared.'#text' }) }
            $notices = Get-ChildItem -LiteralPath $package -File | Where-Object { $_.Name -match '^(LICENSE|NOTICE|COPYING|THIRD.?PARTY)' }
            if ($notices) {
                $noticePath = Join-Path $publish "licenses/$name-$version"
                New-Item -Path $noticePath -ItemType Directory -Force | Out-Null
                foreach ($file in $notices) { Copy-Item -LiteralPath $file.FullName -Destination $noticePath }
            }
            break
        }
        $component
    }
)
@{ bomFormat = "CycloneDX"; specVersion = "1.6"; version = 1; components = $components } |
    ConvertTo-Json -Depth 8 | Set-Content -Encoding utf8 (Join-Path $publish "sbom.cdx.json")

$setup = [IO.Path]::GetFullPath($Output)
New-Item -ItemType Directory -Path (Split-Path $setup -Parent) -Force | Out-Null
if ($Portable) {
    if ([IO.Path]::GetExtension($setup) -ne ".zip") { throw "Portable output must have a .zip extension." }
    New-Item -Path (Join-Path $publish "ESTI.portable") -ItemType File | Out-Null
    $archive = Join-Path $scratch "ESTI-Portable.zip"
    [IO.Compression.ZipFile]::CreateFromDirectory($publish, $archive)
    Move-Item -LiteralPath $archive -Destination $setup -Force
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
& $MakeNsis "/DPAYLOAD=$publish" "/DSETUP=$setup" "/DFILES=$uninstall" (Join-Path $PSScriptRoot "Esti.nsi")
if ($LASTEXITCODE -ne 0) { throw "NSIS compilation failed." }
Write-Output $setup
