#Requires -Version 7.2
# Release tooling needs PowerShell 7 (pwsh): it uses .NET APIs and ConvertFrom-Json -AsHashtable that Windows PowerShell 5.1 lacks.
param(
    [Parameter(Mandatory, ParameterSetName = "Archive")][string]$Archive,
    [Parameter(Mandatory, ParameterSetName = "Installer")][string]$Setup
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
$artifactPath = if ($Setup) { $Setup } else { $Archive }
$artifact = (Resolve-Path -LiteralPath $artifactPath).Path
$root = [IO.Directory]::CreateTempSubdirectory("esti-winui-smoke-").FullName
$folder = Join-Path $root "ESTI WinUI"
$app = $null
$uninstaller = Join-Path $folder "Uninstall.exe"
try {
    if ($Setup) {
        $installer = Start-Process -FilePath $artifact -ArgumentList @("/S", "/Smoke", "/D=$folder") -WindowStyle Hidden -PassThru -Wait
        if ($installer.ExitCode -ne 0 -or !(Test-Path -LiteralPath $uninstaller)) {
            throw "WinUI smoke installation failed with code $($installer.ExitCode)."
        }
        New-Item -ItemType File -Path (Join-Path $folder "ESTI.portable") | Out-Null
    } else {
        [IO.Compression.ZipFile]::ExtractToDirectory($artifact, $folder)
    }
    foreach ($file in "Esti.WinUI.pri", "App.xbf", "ProjectWindow.xbf", "ESTI.portable", "coreclr.dll", "sbom.cdx.json") {
        if (!(Test-Path -LiteralPath (Join-Path $folder $file))) { throw "Missing WinUI payload file $file." }
    }
    $app = Start-Process -FilePath (Join-Path $folder "Esti.WinUI.exe") -WorkingDirectory $folder -WindowStyle Hidden -PassThru
    for ($attempt = 0; $attempt -lt 120; $attempt++) {
        if ($app.WaitForExit(250)) { throw "WinUI exited with code $($app.ExitCode)." }
        $app.Refresh()
        if ($app.MainWindowHandle -ne 0) { break }
    }
    if ($app.MainWindowHandle -eq 0) { throw "The WinUI window did not open." }
    $window = [Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle)

    function Find-Control([string]$Name) {
        $condition = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty, $Name)
        for ($attempt = 0; $attempt -lt 40; $attempt++) {
            $control = $window.FindFirst([Windows.Automation.TreeScope]::Descendants, $condition)
            if ($null -ne $control) { return $control }
            Start-Sleep -Milliseconds 100
        }
        throw "The WinUI control '$Name' was not found."
    }

    function Invoke-Control([string]$Name) {
        $control = Find-Control $Name
        $control.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    }

    function Select-Navigation([string]$Name) {
        $item = Find-Control $Name
        $pattern = $null
        if ($item.TryGetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern, [ref]$pattern)) {
            $pattern.Select()
        } else {
            Invoke-Control $Name
        }
    }

    function Check-BrandPicker([string]$Navigation, [string]$Item) {
        Select-Navigation $Navigation
        $expander = Find-Control "Add branded $Item rate"
        $pattern = $null
        if ($expander.TryGetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern, [ref]$pattern)) {
            $pattern.Expand()
        } else {
            Invoke-Control "Add branded $Item rate"
        }
        Find-Control "Existing $Item" | Out-Null
    }

    Find-Control "New project" | Out-Null
    Invoke-Control "Quick start"
    Find-Control "About ESTI" | Out-Null
    Find-Control "Offline help topic" | Out-Null
    $documentation = (Find-Control "Documentation").GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern)
    if ($documentation.Current.Value -notmatch 'Quick start') { throw "Bundled quick start did not open." }
    if (!(Test-Path -LiteralPath (Join-Path $folder "Data/preferences.sqlite"))) {
        throw "Portable startup did not create local preferences."
    }
    Select-Navigation "Company settings"
    Find-Control "Edit company settings" | Out-Null
    Check-BrandPicker "Branded materials" "material"
    Check-BrandPicker "Branded works" "work"
    Select-Navigation "RateCard"
    Find-Control "RateCard results" | Out-Null
    Find-Control "Works · 2026-Q1" | Out-Null
    Find-Control "Specification" | Out-Null
    Find-Control "Rate (INR)" | Out-Null
    $rateCard = Find-Control "RateCard"
    $expansion = $null
    if ($rateCard.TryGetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern, [ref]$expansion) -and
        $expansion.Current.ExpandCollapseState -eq [Windows.Automation.ExpandCollapseState]::Collapsed) {
        $expansion.Expand()
    }
    Select-Navigation "Notes"
    Find-Control "Chapter" | Out-Null
    Find-Control "154 records · page 1 of 4" | Out-Null
    $settings = Find-Control "Settings"
    $selection = $null
    if ($settings.TryGetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern, [ref]$selection)) {
        $selection.Select()
    } else {
        Invoke-Control "Settings"
    }
    Find-Control "Appearance" | Out-Null
    $system = (Find-Control "System").GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern)
    if (!$system.Current.IsSelected) { throw "System is not the default appearance." }
    foreach ($theme in "Gray 90", "Gray 100", "White", "Gray 10", "System") {
        (Find-Control $theme).GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
        Find-Control "App theme set to $theme." | Out-Null
    }
    foreach ($density in "Comfortable", "Standard", "Compact") {
        (Find-Control $density).GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
        Find-Control "Command density set to $density." | Out-Null
    }
    "WinUI startup, help, Office, RateCard, five appearance choices and three command densities passed."
} finally {
    if ($app -and !$app.HasExited -and (!$app.CloseMainWindow() -or !$app.WaitForExit(2000))) {
        Stop-Process -Id $app.Id
        $app.WaitForExit(5000) | Out-Null
    }
    if ($Setup -and (Test-Path -LiteralPath $uninstaller)) {
        Start-Process -FilePath $uninstaller -ArgumentList "/S" -WindowStyle Hidden -Wait
    }
}
