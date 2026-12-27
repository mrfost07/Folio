<#
.SYNOPSIS
Creates the key that signs Folio's updates and writes its public half into the app.

.DESCRIPTION
Run once. The private key stays in your user folder, outside the repository.
Back it up: installed copies of Folio only accept updates signed with it.
#>
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Folio.UpdateSigning.ps1')

if (Test-Path -LiteralPath $FolioUpdateKeyPath) {
    throw "An update key already exists at $FolioUpdateKeyPath. Replacing it would lock out every installed copy."
}

$parameters = [Security.Cryptography.CngKeyCreationParameters]::new()
$parameters.ExportPolicy = [Security.Cryptography.CngExportPolicies]::AllowPlaintextExport
# $null would become an empty name and leave a second copy in the Windows key store.
$key = [Security.Cryptography.CngKey]::Create(
    [Security.Cryptography.CngAlgorithm]::ECDsaP256, [NullString]::Value, $parameters)
try {
    $folder = Split-Path -Parent $FolioUpdateKeyPath
    [IO.Directory]::CreateDirectory($folder) | Out-Null

    # Only this account may read the folder, before the key is in it.
    & icacls.exe $folder /inheritance:r /grant:r "$($env:USERDOMAIN)\$($env:USERNAME):(OI)(CI)F" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Could not restrict access to $folder." }

    $private = $key.Export([Security.Cryptography.CngKeyBlobFormat]::Pkcs8PrivateBlob)
    [IO.File]::WriteAllText($FolioUpdateKeyPath, [Convert]::ToBase64String($private))
    $public = Get-FolioUpdatePublicKey $key
} finally {
    $key.Dispose()
}

$source = Join-Path $PSScriptRoot '..\src\Folio\Services\UpdateSignature.cs'
$text = [IO.File]::ReadAllText($source)
$pattern = 'internal const string PublicKey = "[^"]*";'
if ([regex]::Matches($text, $pattern).Count -ne 1) { throw "Could not find the public key in $source." }
$text = [regex]::Replace($text, $pattern, "internal const string PublicKey = `"$public`";")
[IO.File]::WriteAllText($source, $text)

Write-Output "Private key: $FolioUpdateKeyPath (keep a copy somewhere safe)"
Write-Output "Public key written to $source"
