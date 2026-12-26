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

    # Tabs along the top and pages in the side panel are list items; other controls may share their names.
    function Find-Page([string]$Name) {
        $condition = [Windows.Automation.AndCondition]::new(
            [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty, $Name),
            [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::ListItem))
        for ($attempt = 0; $attempt -lt 40; $attempt++) {
            $item = $window.FindFirst([Windows.Automation.TreeScope]::Descendants, $condition)
            if ($null -ne $item) { return $item }
            Start-Sleep -Milliseconds 100
        }
        throw "The WinUI page '$Name' was not found."
    }

    function Open-Page([string]$Menu, [string]$Name, [string]$Group) {
        (Find-Page $Menu).GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
        if ($Group) {
            $pattern = $null
            if ((Find-Page $Group).TryGetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern, [ref]$pattern) -and
                $pattern.Current.ExpandCollapseState -ne [Windows.Automation.ExpandCollapseState]::Expanded) { $pattern.Expand() }
        }
        (Find-Page $Name).GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
    }

    function Check-BrandPicker([string]$Page, [string]$Item) {
        Open-Page "Reference" $Page "Catalogues"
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
    Open-Page "Help" "Quick start"
    Find-Control "Offline help topic" | Out-Null
    $documentation = (Find-Control "Documentation").GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern)
    if ($documentation.Current.Value -notmatch 'Quick start') { throw "Bundled quick start did not open." }
    if (!(Test-Path -LiteralPath (Join-Path $folder "Data/preferences.sqlite"))) {
        throw "Portable startup did not create local preferences."
    }
    Open-Page "Company" "Company profile"
    Find-Control "Edit company profile" | Out-Null
    Check-BrandPicker "Branded materials" "material"
    Check-BrandPicker "Branded works" "work"
    # Review builds leave the rate catalogue out.
    $catalogue = Test-Path -LiteralPath (Join-Path $folder "Esti_SOR_CSV/Works1.csv")
    if ($catalogue) {
        Open-Page "Reference" "Work items" "PWD rates"
        Find-Control "Rate card results" | Out-Null
        Find-Control "Specification" | Out-Null
        Find-Control "Rate (₹)" | Out-Null
        Open-Page "Reference" "Notes" "PWD rates"
        Find-Control "Chapter" | Out-Null
        Find-Control "154 records · page 1 of 4" | Out-Null
    }
    Open-Page "File" "Settings"
    Find-Control "Appearance" | Out-Null
    foreach ($density in "Comfortable", "Standard", "Compact") {
        (Find-Control $density).GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
        Find-Control "Command density set to $density." | Out-Null
    }
    "WinUI startup, help, company profile, branded rates, $(if ($catalogue) { 'PWD rates' } else { 'no PWD rates (not in this build)' }) and three command densities passed."
} finally {
    if ($app -and !$app.HasExited -and (!$app.CloseMainWindow() -or !$app.WaitForExit(2000))) {
        Stop-Process -Id $app.Id
        $app.WaitForExit(5000) | Out-Null
    }
    if ($Setup -and (Test-Path -LiteralPath $uninstaller)) {
        Start-Process -FilePath $uninstaller -ArgumentList "/S" -WindowStyle Hidden -Wait
    }
}
