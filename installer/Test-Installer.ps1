#Requires -Version 7.2
# Release tooling needs PowerShell 7 (pwsh): it uses .NET APIs and ConvertFrom-Json -AsHashtable that Windows PowerShell 5.1 lacks.
param([Parameter(Mandatory = $true)][string]$Setup)

$ErrorActionPreference = "Stop"
$Setup = (Resolve-Path -LiteralPath $Setup).Path
$test = [IO.Directory]::CreateTempSubdirectory("esti-install-check-").FullName
$exe = Join-Path $test "Esti.Desktop.exe"

function Install-Esti {
    $process = Start-Process -FilePath $Setup -ArgumentList @("/S", "/Smoke", "/D=$test") -WindowStyle Hidden -PassThru -Wait
    if ($process.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $exe)) { throw "Install failed." }
}
Install-Esti
$sbom = Get-Content -Raw -LiteralPath (Join-Path $test "sbom.cdx.json") | ConvertFrom-Json
if ($sbom.components.Count -lt 10 -or (Get-ChildItem -LiteralPath (Join-Path $test "Esti_SOR_CSV") -Filter "*.csv").Count -ne 5) {
    throw "Installer payload is incomplete."
}
$app = Start-Process -FilePath $exe -WindowStyle Hidden -PassThru
try {
    if ($app.WaitForExit(2500)) { throw "Installed app exited early with code $($app.ExitCode)." }
}
finally {
    if (-not $app.HasExited) {
        if (-not $app.CloseMainWindow() -or -not $app.WaitForExit(3000)) { Stop-Process -Id $app.Id }
    }
}
$fixture = Join-Path $test "user-project.esti"
Set-Content -LiteralPath $fixture -Value "preservation fixture"
Install-Esti
if ((Get-Content -LiteralPath $fixture) -ne "preservation fixture") { throw "Reinstall changed the user file." }
Start-Process -FilePath (Join-Path $test "Uninstall.exe") -ArgumentList "/S" -WindowStyle Hidden -Wait
for ($i = 0; $i -lt 30 -and (Test-Path -LiteralPath $exe); $i++) { Start-Sleep -Milliseconds 250 }
if ((Test-Path -LiteralPath $exe) -or (Get-Content -LiteralPath $fixture) -ne "preservation fixture") {
    throw "Uninstall failed to remove the application or preserve the user file."
}
Remove-Item -LiteralPath $fixture
Write-Output "Install, startup, reinstall and uninstall passed. SBOM contains $($sbom.components.Count) package entries."
