#Requires -Version 7.2
param([string]$Tokens = (Join-Path $PSScriptRoot '../../assets/design-tokens/tokens.json'))
$ErrorActionPreference = 'Stop'
$source = Get-Content -LiteralPath $Tokens -Raw | ConvertFrom-Json -AsHashtable
function ColorCode([string]$role) {
    $hex = $source.palette[$source.color[$role]]
    if ($hex -notmatch '^#[A-Fa-f0-9]{6}$') { throw "Invalid Carbon color for '$role'." }
    "Color.FromArgb(0x$($hex.Substring(1, 2)), 0x$($hex.Substring(3, 2)), 0x$($hex.Substring(5, 2)))"
}
$parts = 'layer', 'background', 'text', 'border', 'action', 'text-on-color' | ForEach-Object { ColorCode $_ }
$variants = @("        public static readonly CarbonPalette Light = new CarbonPalette(`n            $($parts -join ",`n            "));")
$code = @"
 // SPDX-License-Identifier: MIT
 // SPDX-FileCopyrightText: 2026 Holgundi Consulting Works
 // Generated from assets/design-tokens/tokens.json by build/Sync-CarbonTheme.ps1.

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