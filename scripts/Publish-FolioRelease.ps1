<#
.SYNOPSIS
Signs a draft release that GitHub Actions built, publishes it, and offers it to installed copies.

.DESCRIPTION
1. The "Native AOT Distribution Gate" workflow, started with draft-release, builds
   both installers and attaches them to a draft release.
2. This script signs the installers' SHA-256 values with the update key on this PC,
   adds the signatures and makes the release public.
3. It then updates update/stable.json and the download page on the website.
   Installed copies read that file every ten minutes.

.PARAMETER Preview
Checks and signs everything, and shows the feed, without changing anything online.
#>
param(
    [Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version,
    [Parameter(Mandatory)][string]$Summary,
    [switch]$Preview
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Folio.UpdateSigning.ps1')
$repository = 'mrfost07/Folio'
$website = 'mrfost07/mrfost07.github.io'
$tag = "v$Version"

function Invoke-GitHub {
    $output = & gh @args
    if ($LASTEXITCODE -ne 0) { throw "gh $($args[0..1] -join ' ') failed." }
    $output
}

& (Join-Path $PSScriptRoot 'Test-FolioDirectReleaseConsistency.ps1') -ExpectedVersion $Version

$release = Invoke-GitHub release view $tag --repo $repository --json 'assets,isDraft,targetCommitish' |
    Out-String | ConvertFrom-Json
$source = Invoke-GitHub api "repos/$repository/contents/src/Folio/Services/UpdateSignature.cs?ref=$($release.targetCommitish)" --jq '.content' |
    Out-String
$source = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($source))

$work = Join-Path ([IO.Path]::GetTempPath()) "folio-release-$([guid]::NewGuid().ToString('N'))"
[IO.Directory]::CreateDirectory($work) | Out-Null
$key = Open-FolioUpdateKey
try {
    # The build has to contain the matching public key, or installed copies
    # would refuse every later update.
    if (-not $source.Contains("PublicKey = `"$(Get-FolioUpdatePublicKey $key)`"")) {
        throw "The $tag build does not contain the public half of $FolioUpdateKeyPath."
    }

    $installers = @{}
    foreach ($architecture in 'x64', 'arm64') {
        $name = "Folio_Setup_${Version}_$architecture.exe"
        $asset = $release.assets | Where-Object name -eq $name
        if (-not $asset -or $asset.digest -notmatch '^sha256:([0-9a-f]{64})$') {
            throw "$tag has no $name with a SHA-256."
        }

        $sha256 = $Matches[1].ToUpperInvariant()
        $signature = Get-FolioUpdateSignature -Key $key -Version $Version -Architecture $architecture -Sha256 $sha256
        $signatureFile = Join-Path $work "$name.sig"
        [IO.File]::WriteAllText($signatureFile, "$signature`n")
        $installers[$architecture] = @{
            Url = "https://github.com/$repository/releases/download/$tag/$name"
            Sha256 = $sha256
            Size = [long]$asset.size
            Signature = $signature
            File = $signatureFile
        }
    }
} finally {
    $key.Dispose()
}

$x64 = $installers.x64
$arm64 = $installers.arm64
$today = Get-Date
$english = [Globalization.CultureInfo]::GetCultureInfo('en-US')
$feed = [ordered]@{
    schemaVersion = 1
    channel = 'stable'
    version = $Version
    releaseDate = $today.ToString('yyyy-MM-dd')
    mandatory = $false
    downloadUrl = $x64.Url
    sha256 = $x64.Sha256
    size = $x64.Size
    signature = $x64.Signature
    arm64DownloadUrl = $arm64.Url
    arm64Sha256 = $arm64.Sha256
    arm64Size = $arm64.Size
    arm64Signature = $arm64.Signature
    manualDownloadUrl = 'https://mrfost07.github.io/folio/download/'
    releaseNotesUrl = "https://github.com/$repository/releases/tag/$tag"
    summary = [ordered]@{ 'en-US' = $Summary }
} | ConvertTo-Json

# The download page names the version, date and sizes of the current release.
$page = Invoke-GitHub api "repos/$website/contents/folio/download/index.html" | Out-String | ConvertFrom-Json
$html = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($page.content))
if ($html -notmatch '<strong>Folio (\d+\.\d+\.\d+)</strong> · [A-Z][a-z]+ \d+, \d{4}') {
    throw 'The download page no longer has the expected version line.'
}
$html = $html.Replace($Matches[0], "<strong>Folio $Version</strong> · $($today.ToString('MMMM d, yyyy', $english))")
$html = $html.Replace($Matches[1], $Version)
foreach ($entry in @(@('Intel and AMD Windows PCs\.', $x64), @('Windows on ARM PCs\.', $arm64))) {
    $size = ($entry[1].Size / 1MB).ToString('0.0', $english)
    $html = [regex]::Replace($html, "($($entry[0])) [\d.]+ MiB", "`${1} $size MiB")
}
# PowerShell reads a curly apostrophe as a quote, hence the dot.
$html = [regex]::Replace(
    $html,
    '(?s)(<h2>What.s in [\d.]+</h2>\s*)(?:<ul>.*?</ul>|<p>[^<]*</p>)',
    { param($match) "$($match.Groups[1].Value)<p>$([Net.WebUtility]::HtmlEncode($Summary))</p>" })

if ($Preview) {
    Write-Output $feed
    Remove-Item -LiteralPath $work -Recurse
    return
}

function Set-WebsiteFile {
    param([string]$Path, [string]$Content)

    $current = Invoke-GitHub api "repos/$website/contents/$Path" --jq '.sha'
    $request = Join-Path $work 'request.json'
    $body = @{
        message = "Offer Folio $Version"
        content = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($Content))
        sha = "$current".Trim()
    } | ConvertTo-Json
    [IO.File]::WriteAllText($request, $body)
    Invoke-GitHub api --method PUT "repos/$website/contents/$Path" --input $request --jq '.commit.html_url'
}

# The release goes first: the feed must never point at files that are not there.
Invoke-GitHub release upload $tag $x64.File $arm64.File --repo $repository --clobber
Invoke-GitHub release edit $tag --repo $repository --draft=false --latest
Set-WebsiteFile 'folio/download/index.html' $html
Set-WebsiteFile 'folio/update/stable.json' "$feed`n"
Remove-Item -LiteralPath $work -Recurse
Write-Output "Folio $Version is public. Installed copies are offered it once the website has refreshed."
