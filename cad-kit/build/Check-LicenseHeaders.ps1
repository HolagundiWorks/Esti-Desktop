# Checks that every C# source file in src and tests starts with the licence header, and (with -Fix) adds it where it is missing.
#
#   powershell -File build\Check-LicenseHeaders.ps1          list files without the header, exit 1 if any
#   powershell -File build\Check-LicenseHeaders.ps1 -Fix     add the header to those files
#
# The header is two comment lines at the top of the file:
#   // SPDX-License-Identifier: MIT
#   // SPDX-FileCopyrightText: 2026 Holgundi Consulting Works
# Generated folders (obj, bin) are skipped. A file's encoding (with or without a byte order mark) and line endings are kept.
param([switch]$Fix)

$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..")
$licence = "// SPDX-License-Identifier: MIT"
$copyright = "// SPDX-FileCopyrightText: 2026 Holgundi Consulting Works"

$files = Get-ChildItem (Join-Path $root "src"), (Join-Path $root "tests") -Recurse -Filter *.cs -File |
    Where-Object { $_.FullName -notmatch '[\\/](obj|bin)[\\/]' }

$missing = @()
foreach ($file in $files) {
    $bytes = [IO.File]::ReadAllBytes($file.FullName)
    $hasBom = $bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF
    $text = [Text.Encoding]::UTF8.GetString($bytes, $(if ($hasBom) { 3 } else { 0 }), $bytes.Length - $(if ($hasBom) { 3 } else { 0 }))
    $firstLines = ($text -split "`r?`n" | Select-Object -First 3) -join "`n"
    if ($firstLines -like "*SPDX-License-Identifier*") { continue }
    $missing += $file.FullName
    if ($Fix) {
        $nl = if ($text.Contains("`r`n")) { "`r`n" } else { "`n" }
        $new = $licence + $nl + $copyright + $nl + $nl + $text
        [IO.File]::WriteAllText($file.FullName, $new, (New-Object System.Text.UTF8Encoding $hasBom))
    }
}

if ($Fix) { Write-Host ("Added the header to {0} of {1} files." -f $missing.Count, $files.Count); exit 0 }
if ($missing.Count -gt 0) {
    Write-Host ("{0} of {1} source files have no licence header:" -f $missing.Count, $files.Count) -ForegroundColor Red
    $missing | ForEach-Object { Write-Host ("  " + $_.Substring($root.Path.Length + 1)) }
    Write-Host "Run: powershell -File build\Check-LicenseHeaders.ps1 -Fix"
    exit 1
}
Write-Host ("All {0} source files have the licence header." -f $files.Count)
