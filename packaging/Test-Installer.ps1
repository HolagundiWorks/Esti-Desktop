#Requires -Version 7.2
# Release tooling needs PowerShell 7 (pwsh): it uses .NET APIs and ConvertFrom-Json -AsHashtable that Windows PowerShell 5.1 lacks.
param(
    [Parameter(Mandatory = $true)][string]$Setup,
    [string]$PreviousSetup,
    [string]$WorkbookFixture,
    [switch]$WithoutCatalogue,
    [switch]$WinUI,
    [string[]]$CadKitBundle = @()
)

$ErrorActionPreference = "Stop"
$Setup = (Resolve-Path -LiteralPath $Setup).Path
$test = [IO.Directory]::CreateTempSubdirectory("esti-install-check-").FullName
$exe = Join-Path $test $(if ($WinUI) { "Esti.WinUI.exe" } else { "Esti.Desktop.exe" })

function Install-Esti([string]$Package = $Setup) {
    $process = Start-Process -FilePath $Package -ArgumentList @("/S", "/Smoke", "/D=$test") -WindowStyle Hidden -PassThru -Wait
    if ($process.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $exe)) { throw "Install failed." }
}
function Read-Version {
    (Get-Content -Raw -LiteralPath (Join-Path $test "release.json") | ConvertFrom-Json).version
}
$fixture = Join-Path $test "user-project.esti"
$fixtureHash = $null
function New-PreservationFixture {
    if ($WorkbookFixture) { Copy-Item -LiteralPath $WorkbookFixture -Destination $fixture }
    else { Set-Content -LiteralPath $fixture -Value "preservation fixture" }
    (Get-FileHash -LiteralPath $fixture -Algorithm SHA256).Hash
}
function Confirm-Preservation([string]$Stage) {
    if (!(Test-Path -LiteralPath $fixture -PathType Leaf) -or
        (Get-FileHash -LiteralPath $fixture -Algorithm SHA256).Hash -cne $fixtureHash) {
        throw "$Stage changed or removed the preservation fixture."
    }
}
if ($PreviousSetup) {
    $PreviousSetup = (Resolve-Path -LiteralPath $PreviousSetup).Path
    Install-Esti $PreviousSetup
    $previousVersion = Read-Version
    $fixtureHash = New-PreservationFixture
}
Install-Esti
$currentVersion = Read-Version
if ($PreviousSetup) {
    if ($currentVersion -eq $previousVersion) { throw "Upgrade did not change the installed version." }
    Confirm-Preservation "Upgrade"
} else {
    $fixtureHash = New-PreservationFixture
}
$sbom = Get-Content -Raw -LiteralPath (Join-Path $test "sbom.cdx.json") | ConvertFrom-Json
$missingLicence = @($sbom.components | Where-Object { !$_.licenses })
if ($missingLicence.Count) {
    throw "SBOM licence declarations are missing for $($missingLicence.name -join ', ')."
}
$cataloguePath = Join-Path $test "Esti_SOR_CSV"
$catalogueCount = if (Test-Path -LiteralPath $cataloguePath) {
    @(Get-ChildItem -LiteralPath $cataloguePath -Filter "*.csv").Count
} else { 0 }
$expectedCatalogueCount = if ($WithoutCatalogue) { 0 } else { 5 }
if ($sbom.components.Count -lt 10 -or $catalogueCount -ne $expectedCatalogueCount) {
    throw "Installer payload is incomplete."
}
$cadDirectory = Join-Path $test "CAD-KIT"
foreach ($bundle in $CadKitBundle) {
    $original = Get-Item -LiteralPath $bundle
    $installed = Join-Path $cadDirectory $original.Name
    $expected = (Get-FileHash -LiteralPath $original.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    if ((Get-FileHash -LiteralPath $installed -Algorithm SHA256).Hash.ToLowerInvariant() -cne $expected -or
        $expected -cnotin $sbom.components.hashes.content) {
        throw "Installed CAD kit or SBOM hash differs from the input bundle."
    }
}
$portableMarker = Join-Path $test "ESTI.portable"
New-Item -Path $portableMarker -ItemType File | Out-Null
$app = Start-Process -FilePath $exe -WorkingDirectory $test -WindowStyle Hidden -PassThru
try {
    if ($app.WaitForExit(2500)) { throw "Installed app exited early with code $($app.ExitCode)." }
}
finally {
    if (-not $app.HasExited) {
        if (-not $app.CloseMainWindow() -or -not $app.WaitForExit(3000)) {
            $app.Kill()
            if (-not $app.WaitForExit(10000)) { throw "The application did not stop after the startup check." }
        }
    }
    Remove-Item -LiteralPath $portableMarker
}
$expectedExeHash = (Get-FileHash -LiteralPath $exe).Hash
for ($attempt = 1; ; $attempt++) {
    try {
        Remove-Item -LiteralPath $exe -ErrorAction Stop
        break
    }
    catch [IO.IOException], [UnauthorizedAccessException] {
        if ($attempt -ge 8) { throw }
        Start-Sleep -Milliseconds 500
    }
}
Install-Esti
if ((Get-FileHash -LiteralPath $exe).Hash -ne $expectedExeHash) {
    throw "Repair failed to restore the executable."
}
Confirm-Preservation "Repair"
Start-Process -FilePath (Join-Path $test "Uninstall.exe") -ArgumentList "/S" -WindowStyle Hidden -Wait
for ($i = 0; $i -lt 30 -and (Test-Path -LiteralPath $exe); $i++) { Start-Sleep -Milliseconds 250 }
if (Test-Path -LiteralPath $exe) { throw "Uninstall failed to remove the application." }
Confirm-Preservation "Uninstall"
if ($CadKitBundle.Count -gt 0 -and (Test-Path -LiteralPath $cadDirectory)) {
    throw "Uninstall left files in the CAD kit directory."
}
if ($PreviousSetup) {
    Install-Esti $PreviousSetup
    if ((Read-Version) -ne $previousVersion) { throw "Rollback failed to restore the previous version." }
    Confirm-Preservation "Rollback"
    Start-Process -FilePath (Join-Path $test "Uninstall.exe") -ArgumentList "/S" -WindowStyle Hidden -Wait
}
Confirm-Preservation "Final uninstall"
# The source fixture may deliberately be read-only. Delete only the isolated test copy.
Remove-Item -LiteralPath $fixture -Force
Write-Output "Install, startup, repair and uninstall passed. SBOM contains $($sbom.components.Count) components."
if ($PreviousSetup) { Write-Output "Upgrade and rollback passed for $previousVersion and $currentVersion." }
