#Requires -Version 7.2
param([Parameter(Mandatory)][string]$PublishDirectory, [string]$EstimateFixture)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class EstiWorkspaceProbe {
    [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr window);
    [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr window, int x, int y, int width, int height, bool repaint);
}
"@

$source = (Resolve-Path -LiteralPath $PublishDirectory).Path
$run = [IO.Directory]::CreateTempSubdirectory('esti-workspace-check-').FullName
$app = $null
$ae = [Windows.Automation.AutomationElement]
$scope = [Windows.Automation.TreeScope]::Descendants
function Find-Control($parent, [string]$name, [string]$type) {
    $filter = [Windows.Automation.AndCondition]::new(
        [Windows.Automation.PropertyCondition]::new($ae::NameProperty, $name),
        [Windows.Automation.PropertyCondition]::new($ae::ControlTypeProperty, [Windows.Automation.ControlType]::$type))
    for ($attempt = 0; $attempt -lt 60; $attempt++) {
        $match = $parent.FindFirst($scope, $filter)
        if ($match) { return $match }
        Start-Sleep -Milliseconds 150
    }
    throw "Missing accessible $type named '$name'."
}
function Invoke-Command($window, $name) {
    (Find-Control $window $name Button).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
}
function Start-IsolatedWindow([string]$workbookPath) {
    $launch = @{ FilePath=(Join-Path $run 'Esti.WinUI.exe'); WorkingDirectory=$run; PassThru=$true }
    if ($workbookPath) { $launch.ArgumentList = ('"{0}"' -f $workbookPath) }
    $script:app = Start-Process @launch
    for ($attempt = 0; $attempt -lt 80; $attempt++) {
        if ($app.WaitForExit(150)) { throw "ESTI exited with code $($app.ExitCode)." }
        $app.Refresh()
        if ($app.MainWindowHandle -ne [IntPtr]::Zero -and $app.MainWindowTitle -like 'ESTI*') {
            return $app.MainWindowHandle
        }
    }
    throw 'ESTI did not create its main window.'
}
function Select-Named($window, [string]$name, [string]$type) {
    (Find-Control $window $name $type).GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
}
function Expand-Named($window, [string]$name) {
    $filter = [Windows.Automation.AndCondition]::new(
        [Windows.Automation.PropertyCondition]::new($ae::NameProperty, $name),
        [Windows.Automation.PropertyCondition]::new($ae::IsExpandCollapsePatternAvailableProperty, $true))
    for ($attempt = 0; $attempt -lt 60; $attempt++) {
        $match = $window.FindFirst($scope, $filter)
        if ($match) {
            $match.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
            return
        }
        Start-Sleep -Milliseconds 150
    }
    throw "Missing expandable section '$name'."
}
function Resize-Ui([IntPtr]$handle, [double]$dpi, [int]$width) {
    if (![EstiWorkspaceProbe]::MoveWindow($handle, 0, 0, [int]($width * $dpi), [int](900 * $dpi), $true)) {
        throw "Could not resize the workspace to $width DIP."
    }
    Start-Sleep -Milliseconds 450
}
try {
    # Keep this test's appearance and recent files independent of any installed copy.
    Copy-Item -Path (Join-Path $source '*') -Destination $run -Recurse
    $marker = Join-Path $run 'ESTI.portable'
    if (!(Test-Path -LiteralPath $marker -PathType Leaf)) {
        New-Item -Path $marker -ItemType File | Out-Null
    }
    $fixture = ''
    if ($EstimateFixture) {
        $fixture = Join-Path $run 'editor-test.esti'
        Copy-Item -LiteralPath $EstimateFixture -Destination $fixture
    }
    $handle = Start-IsolatedWindow $fixture
    $window = $ae::FromHandle($handle)
    $dpi = [EstiWorkspaceProbe]::GetDpiForWindow($handle) / 96.0
    $settings = Find-Control $window 'Settings' ListItem
    $settings.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Invoke-Command $window 'Component gallery'
    foreach ($width in 550, 1400) {
        if (![EstiWorkspaceProbe]::MoveWindow($handle, 0, 0, [int]($width * $dpi), [int](900 * $dpi), $true)) {
            throw "Could not resize the workspace to $width DIP."
        }
        Start-Sleep -Milliseconds 450
        $commands = (Find-Control $window 'Commands' Text).Current.BoundingRectangle
        $fields = (Find-Control $window 'Fields and selection' Text).Current.BoundingRectangle
        if ($commands.IsEmpty -or $fields.IsEmpty) { throw "Gallery sections clipped at $width DIP." }
        if ($width -eq 550 -and ($fields.X -ne $commands.X -or $fields.Y -le $commands.Y)) {
            throw 'The compact layout should stack its sections.'
        }
        if ($width -eq 1400 -and ($fields.X -le $commands.X -or $fields.Y -ne $commands.Y)) {
            throw 'The expanded layout should pair its sections.'
        }
    }
    $primary = Find-Control $window 'Primary action' Button
    $primary.SetFocus()
    if (!$primary.Current.HasKeyboardFocus) { throw 'The primary action did not accept keyboard focus.' }
    Invoke-Command $window 'Validate fields'
    Find-Control $window 'Item reference is required' Text | Out-Null
    $field = Find-Control $window 'Item reference' Edit
    if (!$field.Current.HasKeyboardFocus) { throw 'Validation did not focus the labelled field.' }
    $disable = Find-Control $window 'Disable sample fields' CheckBox
    $disable.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle()
    if ($field.Current.IsEnabled -or (Find-Control $window 'Disabled action' Button).Current.IsEnabled) {
        throw 'Disabled controls must be reported as disabled to assistive technology.'
    }
    'WinUI gallery layout and accessibility smoke checks passed.'

    if ($fixture) {
        Select-Named $window 'Project workspace' ListItem
        Select-Named $window 'Estimates' TabItem
        Expand-Named $window 'Other estimate routes'
        Invoke-Command $window 'New manual estimate'
        foreach ($width in 550, 1400) {
            Resize-Ui $handle $dpi $width
            $nameBox = (Find-Control $window 'Estimate name (required)' Edit).Current.BoundingRectangle
            $typeBox = (Find-Control $window 'Estimate type' ComboBox).Current.BoundingRectangle
            if ($nameBox.IsEmpty -or $typeBox.IsEmpty) { throw "Estimate fields clipped at $width DIP." }
            Write-Output "Estimate editor at ${width}DIP: name=$nameBox; type=$typeBox"
            # UIA bounds come from two different native templates. Compare row/column
            # placement, not exact pixel alignment of their internal chrome.
            if ($width -eq 550 -and ($typeBox.Top -lt $nameBox.Bottom -or
                    $typeBox.Left -ge $nameBox.Right -or $typeBox.Right -le $nameBox.Left)) {
                throw 'The compact estimate form should stack name and type in the same column.'
            }
            if ($width -eq 1400 -and ($typeBox.Left -lt $nameBox.Right -or
                    $typeBox.Top -ge $nameBox.Bottom -or $typeBox.Bottom -le $nameBox.Top)) {
                throw 'The wide estimate form should pair name and type in the same row.'
            }
        }
        Invoke-Command $window 'Create estimate'
        $name = Find-Control $window 'Estimate name (required)' Edit
        if ($name.Current.HelpText -ne 'Enter an estimate name.') {
            throw 'The required estimate name did not expose validation help.'
        }
        $name.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('Synthetic layout estimate')
        $purpose = Find-Control $window 'Purpose' Edit
        $purpose.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('Portable UI smoke')
        Invoke-Command $window 'Create estimate'
        Find-Control $window 'Estimate saved.' Text | Out-Null
        Stop-Process -Id $app.Id
        if (!$app.WaitForExit(10000)) { throw 'Could not reopen the smoke workbook.' }
        $handle = Start-IsolatedWindow $fixture
        $window = $ae::FromHandle($handle)
        Select-Named $window 'Estimates' TabItem
        $saved = Find-Control $window 'Synthetic layout estimate · Detailed · Portable UI smoke' ListItem
        $saved.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
        Invoke-Command $window 'Edit estimate'
        $reopened = Find-Control $window 'Purpose' Edit
        if ($reopened.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).Current.Value -ne 'Portable UI smoke') {
            throw 'The reopened estimate did not retain its purpose.'
        }
        'Estimate layout, validation, create and reopen smoke checks passed.'
    }
}
catch {
    Get-ChildItem (Join-Path $run 'Data/logs') -File -ErrorAction SilentlyContinue |
        ForEach-Object { Get-Content -LiteralPath $_.FullName -Tail 30 }
    throw
}
finally {
    if ($app -and !$app.HasExited) {
        Stop-Process -Id $app.Id
        if (!$app.WaitForExit(10000)) { throw 'The isolated ESTI process did not stop.' }
    }
    # The target was created by this script directly under the system temporary folder.
    if ([IO.Path]::GetDirectoryName($run) -ne [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath())) {
        throw 'Refusing to remove an unexpected smoke-test path.'
    }
    Remove-Item -LiteralPath $run -Recurse -Force
}
