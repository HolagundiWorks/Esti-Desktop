#Requires -Version 7.2
param([Parameter(Mandatory)][string]$Tokens)
$ErrorActionPreference = 'Stop'
$source = Get-Content -LiteralPath $Tokens -Raw | ConvertFrom-Json -AsHashtable
$neutrals = $source.'$extensions'.'com.holagundi.aorms.winuiNeutrals'
$colors = $source.'$extensions'.'com.holagundi.aorms.winuiAccentPalettes'.Sand
function ColorCode([string]$hex) {
    if ($hex -notmatch '^#[A-Fa-f0-9]{6}$') { throw "Invalid Carbon color '$hex'." }
    "Color.FromArgb(0x$($hex.Substring(1, 2)), 0x$($hex.Substring(3, 2)), 0x$($hex.Substring(5, 2)))"
}
$variants = foreach ($mode in 'light', 'dark') {
    $variant = (Get-Culture).TextInfo.ToTitleCase($mode)
    $neutral = $neutrals[$mode]
    $accent = $colors[$mode]
    $parts = @($neutral.SuiteBackground, $neutral.SuiteSurface, $neutral.SuiteInk, $neutral.SuiteEdge, $accent.accent, $accent.on) |
        ForEach-Object { ColorCode $_ }
    "        public static readonly CarbonPalette $variant = new CarbonPalette(`n            $($parts -join ",`n            "));"
}
$code = @"
 // SPDX-License-Identifier: MIT
 // SPDX-FileCopyrightText: 2026 Holgundi Consulting Works
 // Generated from AORMS-UI eb82b5e48f6f59b8cac20d728ad3708b3d7d140f by build/Sync-CarbonTheme.ps1.

using System.Drawing;

namespace HCW.AutoCAD.Plugin.UI
{
    internal sealed class CarbonPalette
    {
$($variants -join "`n")

        private CarbonPalette(Color background, Color surface, Color ink, Color border, Color accent, Color onAccent)
        {
            Background = background;
            Surface = surface;
            Ink = ink;
            Border = border;
            Accent = accent;
            OnAccent = onAccent;
        }

        public Color Background { get; }
        public Color Surface { get; }
        public Color Ink { get; }
        public Color Border { get; }
        public Color Accent { get; }
        public Color OnAccent { get; }
    }
}
"@
$target = Join-Path (Split-Path $PSScriptRoot -Parent) 'src/HCW.AutoCAD.Plugin/UI/CarbonPalette.g.cs'
[IO.File]::WriteAllText($target, ($code -replace '(?m)^ (?=//)', '') + "`n")