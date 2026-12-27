<#
.SYNOPSIS
Updates real installed copies, the way users get it. For disposable machines only.

.DESCRIPTION
1. Installs the previous release for the current user.
2. Lets that release's own updater install the new version.
3. Lets the new version's updater install it again with no window, as an
   automatic update does.
4. Installs the previous release for all users and runs the new installer by
   hand, which has to keep that choice.
#>
param(
    [Parameter(Mandatory)][string]$PreviousInstaller,
    [Parameter(Mandatory)][string]$NewInstaller,
    [Parameter(Mandatory)][string]$ExpectedVersion
)

$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true') {
    throw 'This installs Folio. Run it on a GitHub Actions runner, not on a PC in use.'
}

$folder = Join-Path $env:LOCALAPPDATA 'Programs\Folio'
$app = Join-Path $folder 'Folio.exe'

function Wait-Installer {
    param([string]$File, [string[]]$Arguments, [string]$Name)

    $process = Start-Process -FilePath $File -ArgumentList $Arguments -PassThru
    if (-not $process.WaitForExit(300000)) {
        $process.Kill()
        throw "$Name did not finish within 5 minutes."
    }
    if ($process.ExitCode -ne 0) {
        Get-Content "$env:LOCALAPPDATA\Folio\Folio.Updater.log" -Tail 30 -ErrorAction SilentlyContinue
        throw "$Name ended with exit code $($process.ExitCode)."
    }
}

function Stop-Folio {
    Get-Process Folio -ErrorAction SilentlyContinue |
        Where-Object Path -eq $app | Stop-Process -Force -ErrorAction SilentlyContinue
}

function Assert-Installed {
    param([string]$Version, [string]$Scope = 'current-user')

    $hive = if ($Scope -eq 'all-users') { 'HKLM:' } else { 'HKCU:' }
    $state = Get-ItemProperty "$hive\Software\Folio\DirectInstall"
    if ($state.InstallScope -ne $Scope -or
        $state.InstallVersion -ne $Version -or
        $state.InstallLocation.TrimEnd('\') -ne $folder) {
        throw "Unexpected registration: $($state.InstallScope), $($state.InstallVersion), $($state.InstallLocation)."
    }
    $actual = (Get-Item -LiteralPath $app).VersionInfo.ProductVersion
    if ($actual -notlike "$Version*") { throw "Folio.exe is $actual instead of $Version." }
    Write-Host "Folio $Version is installed: $Scope."
}

function Update-Folio {
    param([string]$Name, [string[]]$Options)

    # The app copies its updater out of the folder that is about to change.
    $helper = Join-Path ([IO.Path]::GetTempPath()) "folio-helper-$([guid]::NewGuid().ToString('N'))"
    New-Item -ItemType Directory -Path $helper | Out-Null
    Copy-Item -Path (Join-Path $folder 'Folio.Updater.*') -Destination $helper
    Wait-Installer (Join-Path $helper 'Folio.Updater.exe') (@(
        '--pid', '0', '--installer', "`"$NewInstaller`"", '--app', "`"$app`"",
        '--install-dir', "`"$folder`"") + $Options) $Name
    Stop-Folio
}

$previousVersion = [regex]::Match($PreviousInstaller, 'Folio_Setup_([\d.]+)_').Groups[1].Value
Wait-Installer $PreviousInstaller @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/CURRENTUSER') 'First install'
Assert-Installed $previousVersion
Update-Folio "Update from $previousVersion" @('--silent')
Assert-Installed $ExpectedVersion

# Installing the same version again proves nothing unless a file comes back.
$marker = Join-Path $folder 'Assets\folio.ico'
Remove-Item -LiteralPath $marker
Update-Folio 'Unattended update' @('--silent', '--unattended')
Assert-Installed $ExpectedVersion
if (-not (Test-Path -LiteralPath $marker)) { throw 'The unattended update did not replace the files.' }

Wait-Installer (Join-Path $folder 'unins000.exe') @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART') 'Uninstall'
$folder = Join-Path $env:ProgramFiles 'Folio'
$app = Join-Path $folder 'Folio.exe'
Wait-Installer $PreviousInstaller @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/ALLUSERS') 'Install for all users'
Assert-Installed $previousVersion 'all-users'
Stop-Folio
Wait-Installer $NewInstaller @('/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART') 'Update for all users'
Assert-Installed $ExpectedVersion 'all-users'
Write-Host 'All updates went through.'
