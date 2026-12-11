#Requires -Version 7.2
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$app = Join-Path $repo 'src/Esti.WinUI'
$shared = Join-Path $repo 'src/Esti.UI.Carbon/Carbon.WinUI.xaml'
$findings = Get-ChildItem -LiteralPath $app -Recurse -File -Include *.cs,*.xaml |
    Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' } |
    Select-String -Pattern '(?i)#[0-9a-f]{6}(?:[0-9a-f]{2})?(?![0-9a-f])|\b(?:Color|ColorHelper)\.FromArgb\s*\(|\bnew\s+FontFamily\s*\('
if ($findings) { throw "Use shared WinUI color and font tokens.`n$($findings -join "`n")" }

[xml]$resources = Get-Content -LiteralPath $shared -Raw
function Key($element) { $element.GetAttribute('Key', 'http://schemas.microsoft.com/winfx/2006/xaml') }
$primitives = @{}
foreach ($color in $resources.DocumentElement.SelectNodes("*[local-name()='Color']")) {
    $primitives[(Key $color)] = $color.InnerText
}
$themes = @{}
foreach ($theme in $resources.DocumentElement.SelectNodes("*[local-name()='ResourceDictionary.ThemeDictionaries']/*")) {
    $brushes = @{}
    foreach ($brush in $theme.SelectNodes("*[local-name()='SolidColorBrush']")) { $brushes[(Key $brush)] = $brush.Color }
    $themes[(Key $theme)] = $brushes
}
function ColorFor($theme, $key) {
    $value = $themes[$theme][$key]
    if ($value -notmatch '^\{ThemeResource (Carbon\w+)\}$' -or !$primitives.ContainsKey($Matches[1])) {
        throw "Missing Carbon primitive for $theme / $key."
    }
    $primitives[$Matches[1]]
}
function Luminance([string]$color) {
    $rgb = for ($i = 1; $i -lt 6; $i += 2) {
        $channel = [Convert]::ToInt32($color.Substring($i, 2), 16) / 255.0
        if ($channel -le 0.04045) { $channel / 12.92 } else { [Math]::Pow(($channel + 0.055) / 1.055, 2.4) }
    }
    0.2126 * $rgb[0] + 0.7152 * $rgb[1] + 0.0722 * $rgb[2]
}
function AssertContrast($theme, $text, $surface, $minimum) {
    $first = Luminance (ColorFor $theme $text)
    $second = Luminance (ColorFor $theme $surface)
    $ratio = ([Math]::Max($first, $second) + 0.05) / ([Math]::Min($first, $second) + 0.05)
    if ($ratio -lt $minimum) { throw "$theme / $text against $surface has contrast $ratio, minimum $minimum." }
}
if ((ColorFor Light EstiBackground) -ne '#F4F4F4' -or (ColorFor Default EstiBackground) -ne '#161616') {
    throw 'Default themes must retain Carbon Gray 10 and Gray 100.'
}
foreach ($theme in 'Light', 'Default') {
    AssertContrast $theme EstiText EstiBackground 4.5
    AssertContrast $theme EstiTextSecondary EstiLayer 4.5
    AssertContrast $theme AccentButtonForeground AccentButtonBackground 4.5
    AssertContrast $theme AccentButtonForegroundPointerOver AccentButtonBackgroundPointerOver 4.5
    AssertContrast $theme AccentButtonForegroundPressed AccentButtonBackgroundPressed 4.5
    AssertContrast $theme EstiChartSeries EstiLayer 3
}
foreach ($role in 'EstiBackground', 'EstiLayer', 'EstiText', 'EstiTextSecondary', 'EstiChartSeries') {
    if ($themes.HighContrast[$role] -notmatch '^\{ThemeResource SystemColor') { throw "$role must follow Windows High Contrast." }
}
'Shared palette, contrast and application token checks passed.'
