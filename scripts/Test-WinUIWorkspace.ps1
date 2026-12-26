#Requires -Version 7.2
param([Parameter(Mandatory)][string]$PublishDirectory)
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
try {
    # Keep this test's appearance and recent files independent of any installed copy.
    Copy-Item -Path (Join-Path $source '*') -Destination $run -Recurse
    $marker = Join-Path $run 'ESTI.portable'
    if (!(Test-Path -LiteralPath $marker -PathType Leaf)) {
        New-Item -Path $marker -ItemType File | Out-Null
    }
    $env:ESTI_COMPONENT_GALLERY = '1'
    $app = Start-Process -FilePath (Join-Path $run 'Esti.WinUI.exe') -WorkingDirectory $run -PassThru
    for ($attempt = 0; $attempt -lt 80; $attempt++) {
        if ($app.WaitForExit(150)) { throw "ARTO exited with code $($app.ExitCode)." }
        $app.Refresh()
        $handle = $app.MainWindowHandle
        if ($handle -ne [IntPtr]::Zero -and $app.MainWindowTitle -eq 'ARTO') { break }
    }
    if ($handle -eq [IntPtr]::Zero) { throw 'ARTO did not create its main window.' }
    $window = $ae::FromHandle($handle)
    $dpi = [EstiWorkspaceProbe]::GetDpiForWindow($handle) / 96.0
    # Choose File, then Settings, through UI Automation. Typed shortcuts would go to whichever window has the foreground.
    (Find-Control $window 'File' ListItem).GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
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
    'WinUI layout regression and accessibility smoke checks passed.'
}
finally {
    $env:ESTI_COMPONENT_GALLERY = $null
    if ($app -and !$app.HasExited) {
        Stop-Process -Id $app.Id
        if (!$app.WaitForExit(10000)) { throw 'The isolated ARTO process did not stop.' }
    }
    # The target was created by this script directly under the system temporary folder.
    if ([IO.Path]::GetDirectoryName($run) -ne [IO.Path]::TrimEndingDirectorySeparator([IO.Path]::GetTempPath())) {
        throw 'Refusing to remove an unexpected smoke-test path.'
    }
    Remove-Item -LiteralPath $run -Recurse -Force
}
