# Shared by New-FolioUpdateKey.ps1 and Publish-FolioRelease.ps1. Works in
# Windows PowerShell 5.1, whose .NET cannot read or write PEM keys, so the key
# file holds the Base64 of a PKCS #8 blob.

$script:FolioUpdateKeyPath = if ($env:FOLIO_UPDATE_KEY_PATH) {
    $env:FOLIO_UPDATE_KEY_PATH
} else {
    Join-Path $env:USERPROFILE '.folio\update-signing.key'
}

# SubjectPublicKeyInfo header of an uncompressed P-256 point.
$script:P256Header = [Convert]::FromBase64String('MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAE')

function Get-FolioUpdatePublicKey {
    param([Parameter(Mandatory)][Security.Cryptography.CngKey]$Key)

    # BCRYPT_ECCPUBLIC_BLOB: an 8 byte header, then X and Y.
    $blob = $Key.Export([Security.Cryptography.CngKeyBlobFormat]::EccPublicBlob)
    if ($blob.Length -ne 72) { throw 'The update key is not a P-256 key.' }
    [Convert]::ToBase64String([byte[]]($script:P256Header + $blob[8..71]))
}

function Open-FolioUpdateKey {
    if (-not (Test-Path -LiteralPath $script:FolioUpdateKeyPath -PathType Leaf)) {
        throw "Folio's update key is not at $($script:FolioUpdateKeyPath). Restore it from your backup, or set FOLIO_UPDATE_KEY_PATH."
    }

    $bytes = [Convert]::FromBase64String([IO.File]::ReadAllText($script:FolioUpdateKeyPath).Trim())
    [Security.Cryptography.CngKey]::Import(
        $bytes, [Security.Cryptography.CngKeyBlobFormat]::Pkcs8PrivateBlob)
}

function Get-FolioUpdateSignature {
    param(
        [Parameter(Mandatory)][Security.Cryptography.CngKey]$Key,
        [Parameter(Mandatory)][string]$Version,
        [Parameter(Mandatory)][ValidateSet('x64', 'arm64')][string]$Architecture,
        [Parameter(Mandatory)][ValidatePattern('^[0-9A-Fa-f]{64}$')][string]$Sha256
    )

    # The same text as UpdateSignature.BuildPayload in the app.
    $payload = [Text.Encoding]::UTF8.GetBytes(
        "folio-update-v1`n$Version`n$Architecture`n$($Sha256.ToUpperInvariant())")
    $ecdsa = [Security.Cryptography.ECDsaCng]::new($Key)
    try {
        $ecdsa.HashAlgorithm = [Security.Cryptography.CngAlgorithm]::Sha256
        [Convert]::ToBase64String($ecdsa.SignData($payload))
    } finally {
        $ecdsa.Dispose()
    }
}
