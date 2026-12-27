# Publishing a release

GitHub Actions builds the installers. Your PC signs them, because the private update key never leaves it. Installed copies then update themselves.

## Once: create the update key

```powershell
.\scripts\New-FolioUpdateKey.ps1
```

The private key goes to `%USERPROFILE%\.folio\update-signing.key`, and its public half is written into `UpdateSignature.cs`. Commit that file.

Keep a copy of the private key somewhere safe, away from this PC. Installed copies accept only updates signed with it. If it is lost, everyone has to download the next version by hand.

## For every release

1. Set the version in `Folio.csproj`, `Package.appxmanifest`, `Folio.iss` and `Folio.arm64.iss`, and add it to `ReleaseNotesService.KnownReleaseVersions`. Replace the steps in `WhatsNewContent.cs`, which the app shows after the update; a test fails while they describe another version. Write `docs/releases/v<version>.md` and the changelog entry, then merge to `main`.
2. Build both installers and attach them to a draft release. This takes about 20 minutes.

   ```powershell
   gh workflow run distribution-audit.yml --ref main -f draft-release=true
   ```

3. Check the signatures and the feed without changing anything online.

   ```powershell
   .\scripts\Publish-FolioRelease.ps1 -Version 1.6.2 -Summary "One sentence about the release." -Preview
   ```

4. Run the same command without `-Preview`. It signs the draft, makes it public, and updates `update/stable.json` and the download page on the website.

## What installed copies do

- Every ten minutes they read [update/stable.json](https://mrfost07.github.io/folio/update/stable.json), which is under 1 KB. If the website can't be reached, they ask GitHub for the latest release.
- A newer version is offered only if its signature matches the version, the processor type and the SHA-256.
- The download starts at once, except over mobile data, while roaming, or over a data limit. Folio 1.6.1 and earlier also skip Wi-Fi that Windows marks as metered. The SHA-256 is checked after the download and again right before the installer runs.
- A notice counts down 20 seconds, then the update installs and Folio restarts. **Later** waits an hour. The notice waits for full-screen apps, open Folio windows and file transfers. The settings are backed up first. After three failed tries, that version waits for a click.
- Folio 1.6.0 has no notice. It installs once the PC has been unused for five minutes.
- Folio installed for all users always waits for a click, because Windows asks for administrator permission.

Folio 1.5.9 and earlier check once a day, don't know the signature, and always ask before installing.

The update signature is separate from the Windows publisher signature described in the [code signing policy](code-signing.md).
