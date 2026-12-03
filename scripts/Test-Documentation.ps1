#Requires -Version 7.2
$ErrorActionPreference = "Stop"
Push-Location (Split-Path $PSScriptRoot -Parent)
try {
    $files = @(git -c core.quotepath=false ls-files --cached --others --exclude-standard)
    if ($LASTEXITCODE -ne 0) { throw "Could not list repository files." }
    $paths = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    foreach ($file in $files) {
        $path = $file
        while ($path -and $paths.Add($path)) {
            $path = (Split-Path $path -Parent).Replace('\', '/')
        }
    }
    $errors = foreach ($file in $files) {
        if ($file -notlike '*.md' -or $file -like 'docs/reference/*') { continue }
        $folder = Split-Path (Join-Path $PWD.Path $file) -Parent
        foreach ($link in [regex]::Matches((Get-Content -Raw -LiteralPath $file), '\]\(<?([^\s()#<>]+)(?:#[^\s)<>]*)?>?\)')) {
            $target = [Uri]::UnescapeDataString($link.Groups[1].Value)
            if ($target -match '^[a-zA-Z][a-zA-Z0-9+.-]*:') { continue }
            $absolute = [IO.Path]::GetFullPath($target, $folder)
            $relative = [IO.Path]::GetRelativePath($PWD.Path, $absolute).Replace('\', '/')
            if ($relative -ne '.' -and !$paths.Contains($relative)) { "$file -> $target" }
        }
    }
    if ($errors) { throw ("Missing or incorrectly cased documentation paths:" + "`n" + ($errors -join "`n")) }
    "Repository documentation paths passed."
} finally {
    Pop-Location
}
