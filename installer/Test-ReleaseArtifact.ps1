#Requires -Version 7.2
param(
    [Parameter(Mandatory = $true)][string]$Artifact,
    [ValidatePattern('^[A-Fa-f0-9]{40}$')][string]$SignerThumbprint
)

$ErrorActionPreference = "Stop"
$file = Get-Item -LiteralPath $Artifact
$expected = (Get-Content -LiteralPath "$($file.FullName).sha256" -Raw).Trim()
$actual = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
if ($expected -cne "$actual  $($file.Name)") { throw "The SHA-256 checksum does not match." }
if ($SignerThumbprint) {
    if ($file.Extension -ne ".exe") { throw "Verify the signed executable inside a portable archive separately." }
    $signature = Get-AuthenticodeSignature -LiteralPath $file.FullName
    if ($signature.Status -ne "Valid" -or $signature.SignerCertificate.Thumbprint -ne $SignerThumbprint) {
        throw "Authenticode validation or the expected signer check failed."
    }
}
"Verified $($file.Name)"
