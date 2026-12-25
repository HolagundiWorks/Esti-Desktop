#Requires -Version 7.2
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
# Print only paths and commit IDs if a suspected credential is found.
$pattern = '-----BEGIN (RSA |EC |OPENSSH |DSA |ENCRYPTED )?PRIVATE KEY-----|gh[pousr]_[A-Za-z0-9]{36}|github_pat_[A-Za-z0-9_]{60,}|(AKIA|ASIA)[A-Z0-9]{16}|sb_secret_[A-Za-z0-9_-]{20,}|eyJ[A-Za-z0-9_-]{10,}\.eyJ[A-Za-z0-9_-]{20,}\.'
$current = @(git -C $root grep -IlE -e $pattern -- . ':!scripts/Test-RepositorySecrets.ps1')
if ($LASTEXITCODE -gt 1) { throw "Could not scan tracked files." }
$history = @(git -C $root log --all --format='%h' --name-only -G $pattern -- . ':!scripts/Test-RepositorySecrets.ps1')
if ($LASTEXITCODE -ne 0) { throw "Could not scan Git history." }
if ($current -or $history) {
    Write-Output ($current + $history)
    throw "Potential credential material detected. Investigate the listed paths privately."
}
"No configured credential patterns matched tracked files or available Git history."
