#Requires -Version 7.2
$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot -Parent
$app = Join-Path $repo 'src/Esti.WinUI'
$shared = Join-Path $repo 'src/Esti.UI.Carbon/Carbon.WinUI.xaml'
$findings = Get-ChildItem -LiteralPath $app -Recurse -File -Include *.cs,*.xaml |
    Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' } |
    Select-String -Pattern '(?i)#[0-9a-f]{6}(?:[0-9a-f]{2})?(?![0-9a-f])|\b(?:Color|ColorHelper)\.FromArgb\s*\(|\bnew\s+FontFamily\s*\('
if ($findings) { throw "Use shared WinUI color and font tokens.`n$($findings -join "`n")" }

& (Join-Path $PSScriptRoot 'Export-DesignTokens.ps1') -Check
$tokens = Get-Content -LiteralPath (Join-Path $repo 'assets/design-tokens/tokens.json') -Raw | ConvertFrom-Json -AsHashtable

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
# The apps are light only, in the colours, sizes and font of assets/design-tokens/tokens.json.
if (Compare-Object @($themes.Keys | Sort-Object) @('HighContrast', 'Light')) { throw 'Keep the Light and HighContrast themes only.' }
foreach ($color in $primitives.Keys) {
    $name = $color.Substring(6, 1).ToLowerInvariant() + $color.Substring(7)
    if ($tokens.palette[$name] -ne $primitives[$color]) { throw "$color is $($primitives[$color]), but the $name token is $($tokens.palette[$name])." }
}
$roles = @{
    EstiBackground = 'background'; EstiLayer = 'layer'; EstiField = 'field'; EstiHighlight = 'highlight'; EstiBorder = 'border'; EstiText = 'text'; EstiTextSecondary = 'text-secondary'
    EstiInteractiveText = 'link'; EstiDangerForeground = 'error'; EstiDangerBackground = 'error'; EstiSupportSuccess = 'success-text'
    EstiSupportWarning = 'warning'; EstiSupportError = 'error'; EstiSupportInformation = 'info'; TextControlBorderBrushFocused = 'focus'
    TextControlBorderBrush = 'border-strong'; ListViewItemBackgroundSelected = 'highlight'
    AccentButtonBackground = 'action'; AccentButtonBackgroundPointerOver = 'action-hover'; AccentButtonBackgroundPressed = 'action-pressed'
}
foreach ($role in $roles.Keys) {
    if ((ColorFor Light $role) -ne $tokens.palette[$tokens.color[$roles[$role]]]) { throw "$role must be the $($roles[$role]) token." }
}
$pages = [xml](Get-Content -LiteralPath (Join-Path $app 'App.xaml') -Raw), [xml](Get-Content -LiteralPath (Join-Path $repo 'src/Esti.Takeoff/App.xaml') -Raw)
foreach ($page in $pages) { if ($page.DocumentElement.RequestedTheme -ne 'Light') { throw 'Every app must set RequestedTheme="Light".' } }
function Values($document) {
    $values = @{}
    foreach ($number in $document.SelectNodes("//*[local-name()='Double']")) { $values[(Key $number)] = [double]$number.InnerText }
    $values
}
function AssertSize($values, $key, $token) { if ($values[$key] -ne $token) { throw "$key is $($values[$key]), but the token is $token." } }
$type = Values $resources
AssertSize $type EstiLabelSize $tokens.type.caption
AssertSize $type EstiBodySize $tokens.type.body
AssertSize $type EstiSectionSize $tokens.type.title
AssertSize $type EstiTitleSize $tokens.type.headline
foreach ($page in $pages) {
    $sizes = Values $page
    AssertSize $sizes ControlContentThemeFontSize $tokens.type.body
    foreach ($key in 'TextControlThemeMinHeight', 'ComboBoxMinHeight') { AssertSize $sizes $key $tokens.size.desktop.input }
}
foreach ($constant in @(
        @('src/Esti.UI.Carbon/WorkspaceSpacing.cs', 'Hairline', $tokens.space.hairline), @('src/Esti.UI.Carbon/WorkspaceSpacing.cs', 'Fine', $tokens.space.fine),
        @('src/Esti.UI.Carbon/WorkspaceSpacing.cs', 'Micro', $tokens.space.micro), @('src/Esti.UI.Carbon/WorkspaceSpacing.cs', 'Related', $tokens.space.related),
        @('src/Esti.UI.Carbon/WorkspaceSpacing.cs', 'Gutter', $tokens.space.group), @('src/Esti.UI.Carbon/WorkspaceSpacing.cs', 'Padding', $tokens.space.group),
        @('src/Esti.UI.Carbon/WorkspaceSpacing.cs', 'Section', $tokens.space.section), @('src/Esti.UI.Carbon/WorkspaceSpacing.cs', 'Major', $tokens.space.major),
        @('src/Esti.WinUI/CarbonDesktop.cs', 'CommandHeight', $tokens.size.button), @('src/Esti.WinUI/CarbonDesktop.cs', 'CompactControlHeight', $tokens.size.desktop['in-table']))) {
    $file, $name, $token = $constant
    if ((Get-Content -LiteralPath (Join-Path $repo $file) -Raw) -notmatch "\b$name = $token;") { throw "$name in $file must be $token." }
}
if ((Get-Content -LiteralPath $shared -Raw) -notmatch "#$([regex]::Escape($tokens.font.family))</FontFamily>") { throw "EstiFont must be $($tokens.font.family)." }
foreach ($theme in 'Light') {
    AssertContrast $theme EstiText EstiBackground 4.5
    AssertContrast $theme EstiText EstiLayer 4.5
    AssertContrast $theme EstiText EstiField 4.5
    AssertContrast $theme EstiText ListViewItemBackgroundSelected 4.5
    AssertContrast $theme TextControlBorderBrush EstiBackground 3
    AssertContrast $theme EstiTextSecondary EstiBackground 4.5
    AssertContrast $theme EstiTextSecondary EstiLayer 4.5
    AssertContrast $theme EstiInteractiveText EstiLayer 4.5
    AssertContrast $theme EstiDangerForeground EstiLayer 4.5
    AssertContrast $theme AccentButtonForeground AccentButtonBackground 4.5
    AssertContrast $theme AccentButtonForegroundPointerOver AccentButtonBackgroundPointerOver 4.5
    AssertContrast $theme AccentButtonForegroundPressed AccentButtonBackgroundPressed 4.5
    AssertContrast $theme EstiChartSeries EstiLayer 3
}
foreach ($role in 'EstiBackground', 'EstiLayer', 'EstiText', 'EstiTextSecondary', 'EstiChartSeries') {
    if ($themes.HighContrast[$role] -notmatch '^\{ThemeResource SystemColor') { throw "$role must follow Windows High Contrast." }
}
'Shared palette, contrast and application token checks passed.'
