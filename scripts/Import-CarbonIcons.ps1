<#
.SYNOPSIS
Writes src/Esti.WinUI/CarbonIcons.g.cs from extracted @carbon/icons and @carbon/pictograms packages (Apache-2.0).
.EXAMPLE
./scripts/Import-CarbonIcons.ps1 -Icons <extracted>/icons/package -Pictograms <extracted>/pictograms/package
#>
param([Parameter(Mandatory)][string]$Icons, [Parameter(Mandatory)][string]$Pictograms)
$ErrorActionPreference = 'Stop'

$iconNames = 'add', 'arrow--left', 'book', 'box', 'building', 'calculator', 'catalog', 'category', 'checkmark',
    'chevron--left', 'chevron--right', 'close', 'copy', 'dashboard', 'document', 'document--add', 'document--pdf',
    'download', 'edit', 'enterprise', 'floorplan', 'folder--open', 'help', 'information', 'keyboard', 'layers', 'license',
    'link', 'list', 'list--checked', 'logout', 'map', 'money', 'partnership', 'pin', 'pin--filled', 'receipt', 'redo', 'ruler', 'save',
    'settings', 'tools', 'trash-can', 'undo', 'upload', 'user--multiple', 'view', 'xls'
$pictogramNames = 'construct', 'documentation', 'folder', 'handshake', 'receipt', 'user'

# Re-emits path data with every command and number separated, which the XAML path syntax always accepts.
function ConvertTo-XamlPath([string]$data) {
    $arity = @{ M = 2; L = 2; H = 1; V = 1; C = 6; S = 4; Q = 4; T = 2; A = 7; Z = 0 }
    $number = [regex]'\G[\s,]*([+-]?(?:\d*\.\d+|\d+\.?)(?:[eE][+-]?\d+)?)'
    $flag = [regex]'\G[\s,]*([01])'
    $command = [regex]'\G[\s,]*([MmLlHhVvCcSsQqTtAaZz])'
    $out = [System.Text.StringBuilder]::new()
    $at = 0; $letter = ''
    while ($at -lt $data.Length) {
        $found = $command.Match($data, $at)
        if ($found.Success) { $letter = $found.Groups[1].Value; $at += $found.Length }
        elseif (-not $number.Match($data, $at).Success) { if ($data.Substring($at).Trim()) { throw "Bad path: $data" }; break }
        [void]$out.Append($letter)
        $count = $arity[$letter.ToUpperInvariant()]
        for ($i = 0; $i -lt $count; $i++) {
            $pattern = if ($letter -eq 'A' -and ($i -eq 3 -or $i -eq 4)) { $flag } else { $number }
            $value = $pattern.Match($data, $at)
            if (-not $value.Success) { throw "Bad path: $data" }
            $at += $value.Length
            [void]$out.Append(' ').Append($value.Groups[1].Value)
        }
        [void]$out.Append(' ')
        if ($letter -ceq 'M') { $letter = 'L' } elseif ($letter -ceq 'm') { $letter = 'l' }
    }
    $out.ToString().Trim()
}

# WinUI measures a relative move after a closed shape from the last point drawn, not from the start of that shape as SVG
# does. The move is written as an absolute one, so both read it the same way.
function ConvertTo-AbsoluteMove([string]$path) {
    $c = [cultureinfo]::InvariantCulture
    $x = 0.0; $y = 0.0; $startX = 0.0; $startY = 0.0; $closed = $false
    $parts = foreach ($part in [regex]::Matches($path, '([MmLlHhVvCcSsQqTtAaZz])([^MmLlHhVvCcSsQqTtAaZz]*)')) {
        $letter = $part.Groups[1].Value; $text = $part.Value.Trim()
        [double[]]$v = @($part.Groups[2].Value -split '[\s,]+' | Where-Object { $_ } | ForEach-Object { [double]::Parse($_, $c) })
        $relative = [char]::IsLower($letter[0]); $baseX = $relative ? $x : 0.0; $baseY = $relative ? $y : 0.0
        switch ($letter.ToUpperInvariant()) {
            'Z' { $x = $startX; $y = $startY }
            'H' { $x = $baseX + $v[-1] }
            'V' { $y = $baseY + $v[-1] }
            default { $x = $baseX + $v[-2]; $y = $baseY + $v[-1] }
        }
        if ($letter -eq 'M') {
            if ($relative -and $closed) { $text = 'M {0} {1}' -f [math]::Round($x, 4).ToString($c), [math]::Round($y, 4).ToString($c) }
            $startX = $x; $startY = $y
        }
        $closed = $letter -eq 'Z'
        $text
    }
    $parts -join ' '
}
function Get-Shape($node) {
    foreach ($child in $node.ChildNodes) {
        if ($child.NodeType -ne 'Element' -or $child.GetAttribute('fill') -eq 'none' -or $child.LocalName -in 'title', 'defs', 'style') { continue }
        $n = { param($name) [double]::Parse($(if ($child.GetAttribute($name)) { $child.GetAttribute($name) } else { '0' }), [cultureinfo]::InvariantCulture) }
        switch ($child.LocalName) {
            'g' { Get-Shape $child }
            'path' { ConvertTo-AbsoluteMove (ConvertTo-XamlPath $child.GetAttribute('d')) }
            'rect' { $x = & $n x; $y = & $n y; $w = & $n width; $h = & $n height; "M $x $y h $w v $h h $(-$w) Z" }
            'circle' { $r = & $n r; $x = & $n cx; $y = & $n cy; "M $($x - $r) $y a $r $r 0 1 0 $(2 * $r) 0 a $r $r 0 1 0 $(-2 * $r) 0 Z" }
            'polygon' { "M $(($child.GetAttribute('points').Trim() -split '[\s,]+') -join ' ') Z" }
            default { throw "Unsupported element $($child.LocalName)" }
        }
    }
}

function Get-Entry([string]$file) {
    [xml]$svg = Get-Content -Raw -LiteralPath $file
    $size = [int](($svg.DocumentElement.GetAttribute('viewBox') -split '\s+')[2])
    "($size, `"F1 $((Get-Shape $svg.DocumentElement) -join ' ')`")"
}

$lines = @('// <auto-generated>Written by scripts/Import-CarbonIcons.ps1. Carbon icons and pictograms, Apache-2.0.</auto-generated>',
    'namespace Esti.WinUI;', '', 'internal static class CarbonIcons', '{')
foreach ($set in @(@{ Name = 'Icons'; Names = $iconNames; Root = "$Icons/svg/32" }, @{ Name = 'Pictograms'; Names = $pictogramNames; Root = "$Pictograms/svg" })) {
    $lines += "    public static readonly Dictionary<string, (int Size, string Data)> $($set.Name) = new()"
    $lines += '    {'
    foreach ($name in $set.Names) { $lines += "        [`"$name`"] = $(Get-Entry (Join-Path $set.Root "$name.svg"))," }
    $lines += '    };'
}
$lines += '}'
Set-Content -LiteralPath (Join-Path $PSScriptRoot '../src/Esti.WinUI/CarbonIcons.g.cs') -Value $lines -Encoding utf8
"Wrote $($iconNames.Count) icons and $($pictogramNames.Count) pictograms."
