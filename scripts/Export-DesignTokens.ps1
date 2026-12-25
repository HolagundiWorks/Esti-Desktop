#Requires -Version 7.2
# Writes the CSS and Android copies of assets/design-tokens/tokens.json. With -Check it only reports a copy that is out of date.
param([switch]$Check)
$ErrorActionPreference = 'Stop'
$folder = Join-Path (Split-Path $PSScriptRoot -Parent) 'assets/design-tokens'
$tokens = Get-Content -LiteralPath (Join-Path $folder 'tokens.json') -Raw | ConvertFrom-Json -AsHashtable
$colors = [ordered]@{}
foreach ($role in $tokens.color.Keys) {
    $value = $tokens.palette[$tokens.color[$role]]
    if ($value -cnotmatch '^#[0-9A-F]{6}$') { throw "Color role $role has no valid palette entry." }
    $colors[$role] = $value
}
$note = 'Generated from tokens.json by scripts/Export-DesignTokens.ps1. Do not edit.'

$css = @("/* $note */", ':root {', '  color-scheme: light;')
$css += foreach ($role in $colors.Keys) { "  --arto-${role}: $($colors[$role].ToLowerInvariant());" }
$css += "  --arto-font: `"$($tokens.font.family)`", $($tokens.font.fallback);"
$css += foreach ($step in $tokens.type.Keys) { "  --arto-type-${step}: $($tokens.type[$step])px;" }
$css += foreach ($step in $tokens.space.Keys) { "  --arto-space-${step}: $($tokens.space[$step])px;" }
$css += "  --arto-icon: $($tokens.size.icon)px;", "  --arto-button: $($tokens.size.button)px;"
$css += foreach ($part in $tokens.size.web.Keys) { "  --arto-${part}: $($tokens.size.web[$part])px;" }
$css += "  --arto-motion-fast: $($tokens.motion['fast-ms'])ms;", '}'

# The names the phone apps already use in res/values/colors.xml, in their order.
$android = @('<?xml version="1.0" encoding="utf-8"?>', "<!-- $note -->", '<resources>')
$android += foreach ($role in 'background', 'layer', 'field', 'raised', 'text', 'text-secondary', 'border', 'border-strong', 'link', 'highlight', 'error') {
    "    <color name=`"$($role.Replace('-', '_'))`">$($colors[$role])</color>"
}
$android += '</resources>'

$stale = foreach ($copy in @{ 'tokens.css' = $css; 'android/colors.xml' = $android }.GetEnumerator()) {
    $path = Join-Path $folder $copy.Key
    $text = ($copy.Value -join "`n") + "`n"
    if (!$Check) { [IO.File]::WriteAllText($path, $text); continue }
    if (!(Test-Path -LiteralPath $path) -or (Get-Content -LiteralPath $path -Raw).Replace("`r`n", "`n") -cne $text) { $copy.Key }
}
if ($stale) { throw "Run scripts/Export-DesignTokens.ps1. Out of date: $($stale -join ', ')." }
