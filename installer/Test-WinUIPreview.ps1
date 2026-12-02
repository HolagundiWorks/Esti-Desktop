#Requires -Version 7.2
# Release tooling needs PowerShell 7 (pwsh): it uses .NET APIs and ConvertFrom-Json -AsHashtable that Windows PowerShell 5.1 lacks.
param([Parameter(Mandatory = $true)][string]$Archive)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes
$zip = (Resolve-Path -LiteralPath $Archive).Path
$root = [IO.Directory]::CreateTempSubdirectory("esti-winui-smoke-").FullName
$folder = Join-Path $root "ESTI WinUI"
[IO.Compression.ZipFile]::ExtractToDirectory($zip, $folder)
foreach ($file in "Esti.WinUI.pri", "App.xbf", "ProjectWindow.xbf", "ESTI.portable", "coreclr.dll", "sbom.cdx.json") {
    if (!(Test-Path -LiteralPath (Join-Path $folder $file))) { throw "Missing WinUI payload file $file." }
}

$app = Start-Process -FilePath (Join-Path $folder "Esti.WinUI.exe") -WorkingDirectory $folder -WindowStyle Hidden -PassThru
try {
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

    function Open-Menu([string]$Name) {
        $menu = Find-Control $Name
        $pattern = $null
        if ($menu.TryGetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern, [ref]$pattern)) {
            $pattern.Expand()
        } else {
            $menu.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
        }
    }

    Find-Control "New project" | Out-Null
    if (!(Test-Path -LiteralPath (Join-Path $folder "Data/preferences.sqlite"))) {
        throw "Portable startup did not create local preferences."
    }
    Open-Menu "Project"
    Invoke-Control "Project list"
    Open-Menu "Office"
    Invoke-Control "Company settings"
    Find-Control "Edit company settings" | Out-Null
    Open-Menu "Resources"
    Invoke-Control "RateCard"
    Find-Control "RateCard results" | Out-Null
    Find-Control "Works · 2026-Q1" | Out-Null
    Find-Control "Specification" | Out-Null
    Find-Control "Rate (INR)" | Out-Null
    Invoke-Control "Notes"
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
    foreach ($theme in "Dark", "Light", "System") {
        (Find-Control $theme).GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
        Find-Control "App theme set to $theme." | Out-Null
    }
    "WinUI startup, local preferences, Company settings, RateCard, Notes and all three appearance choices passed."
} finally {
    if (!$app.HasExited -and (!$app.CloseMainWindow() -or !$app.WaitForExit(2000))) {
        Stop-Process -Id $app.Id
        $app.WaitForExit(5000) | Out-Null
    }
}
