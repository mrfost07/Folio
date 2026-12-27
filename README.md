<p align="center">
  <a href="https://github.com/mrfost07/Folio">
    <img src="docs/images/brand/logo-512.png" width="128" height="128" alt="Folio Logo" />
  </a>
</p>

# Folio

**A free, open-source, local-first Windows desktop organizer with native-feeling WinUI 3 widgets.**

> External pull requests are not being merged at this time — bug reports, ideas, and discussions are very welcome via Issues / Discussions. See [CONTRIBUTING.md](CONTRIBUTING.md).

[![CI](https://github.com/mrfost07/Folio/actions/workflows/ci.yml/badge.svg)](https://github.com/mrfost07/Folio/actions/workflows/ci.yml)
[![Release 1.6.2](https://img.shields.io/badge/release-1.6.2-2563EB.svg)](https://github.com/mrfost07/Folio/releases/tag/v1.6.2)
[![Windows 10/11](https://img.shields.io/badge/Windows-10%2F11-0078D4.svg)](#system-requirements)
[![x64 and ARM64](https://img.shields.io/badge/architecture-x64%20%7C%20ARM64-5C2D91.svg)](#download)
[![License: GPL v3](https://img.shields.io/badge/license-GPLv3-blue.svg)](LICENSE)
[![GitHub stars](https://img.shields.io/github/stars/mrfost07/Folio?style=flat&color=yellow)](https://github.com/mrfost07/Folio/stargazers)
[![Downloads](https://img.shields.io/github/downloads/mrfost07/Folio/total?style=flat&color=brightgreen)](https://github.com/mrfost07/Folio/releases)

![Folio on the Windows desktop with app, file, folder, and weather widgets and desktop search open](docs/images/screenshots/en-us/folio-desktop.jpg)

[Watch the desktop demo](https://mrfost07.github.io/folio/#demo)

Folio adds file widgets and everyday tools to the Windows desktop. Drop files, apps, and folders into a widget to show them there. The files stay where they are, stay visible on the desktop, and are never copied. Moving an item to another widget only changes which widget shows it. You can also map an existing folder to browse its contents directly.

With the direct installer, select desktop items and right-click **Send to → Folio (one widget)** or **Folio (split by type)**. On Windows 11, **Send to** is under **Show more options**. The widgets show the same items, and Explorer keeps the original icons and desktop layout.

You can also select desktop icons and choose **Group desktop** or **Group by type** in the Folio tray menu. Folio uses the selected files, app shortcuts, and folders. Windows system icons such as **This PC** are skipped. To add items by dragging, drop them onto a Folio file widget.

Hold **Ctrl+left Alt** before dragging one desktop icon onto another to create a widget containing both. Windows keeps drawing the original icons and handling ordinary drags.

Removing an item from a widget never changes the file. Choose **Move to Recycle Bin** in its menu to delete the file itself. To keep only the widgets on the desktop, choose **Hide desktop icons** in the Folio tray menu. This hides every icon on the desktop screen, including the Recycle Bin. The files are not marked hidden, moved, or changed, and File Explorer still lists them.

Earlier versions created shortcuts for grouped items and could hide the originals. At the first start, this version makes the originals visible, shows them in the same widgets, and moves the shortcuts it had created to the Recycle Bin.

Use **Collapse all to titles** in **Settings → Capsule mode** to turn widgets into small, name-only capsules.

## Mica and Acrylic on the desktop

Folio uses native-feeling Windows materials and keeps ordinary desktop files and folders in place.

## Folio at a glance

| | |
| --- | --- |
| **Platform** | Windows 10/11, x64 and ARM64 |
| **Technology** | C#, WinUI 3, .NET 10 Native AOT, Windows App SDK 2.5.1, Rust native Shell layer |
| **Storage model** | Local-first; files, notes, tasks, settings, and layouts remain on the PC |
| **Languages** | English, Simplified Chinese, Traditional Chinese, Japanese, German, Brazilian Portuguese, Hindi, Spanish, French, Arabic, Bengali, Russian, Korean |
| **License** | GPL-3.0-only |

All thirteen selectable languages share the same resource-key and formatting-placeholder coverage.

## Download

Download Folio 1.6.2 from [GitHub Releases](https://github.com/mrfost07/Folio/releases/tag/v1.6.2):

- [Folio 1.6.2 for x64](https://github.com/mrfost07/Folio/releases/download/v1.6.2/Folio_Setup_1.6.2_x64.exe), recommended for most Intel and AMD PCs.
- [Folio 1.6.2 for ARM64](https://github.com/mrfost07/Folio/releases/download/v1.6.2/Folio_Setup_1.6.2_arm64.exe), recommended for Snapdragon, Surface Pro X, and other Windows on ARM PCs.

Both packages are Full Native AOT builds with the matching private Windows App Runtime 2.5.1, so they can install offline without downloading a separate .NET 10 or Windows App Runtime package.

Every release publishes a matching `.sha256` sidecar for each installer. Code signing is integrated via SignPath: starting with the first release published after the production certificate is issued, installers are signed by the SignPath Foundation; until then, verify the hash before running an installer. See the [code signing policy](docs/code-signing.md) for details.

> Folio itself installs for the current user by default.

## Features

### File organizer and folder widgets

- Create managed file widgets backed by ordinary folders, or map an existing folder without moving it.
- Use icon or list layouts, title styles, detail and path controls, manual or rule-based sorting, compact display density, per-widget icon size override, and one-line, two-line, or hidden file names. Widgets resize down to 50×50.
- Reorder items directly and create folders with automatic scrolling and inline naming. Manual order is restored after restart.
- Stack files manually, or let automatic grouping do it as a separate opt-in switch. A stack can expand inside the widget or open as an Adaptive, 3×3, or 5×5 popover that shares the grid's icon size, density, selection, and Ctrl+mouse-wheel behavior and stays within screen edges.
- Drop files, apps, and folders to show them in place by default. Hold Ctrl to copy, Shift to move, or Alt to create a shortcut. Dropping onto a folder inside a widget works like in File Explorer. To change the default, open **Settings → File widgets → Drag-and-drop behavior**. Drop files onto an application shortcut tile to open them with that application.
- Shell copy and move operations show per-item progress while keeping the source, destination, and receiving folders protected from conflicting changes.
- Move existing files into managed storage through a copy-first migration with preview, per-phase progress, verification, and resumable retry; the source is never auto-deleted. Choosing a storage root on a network drive, a removable disk, the system drive, or a desktop-overlapping folder warns up front.
- Create shortcuts, permanently delete with confirmation and partial-result reporting, run a supported executable as administrator, or open the rest of the native Shell menu near the pointer.
- Drop content from Explorer, other apps, or a browser; remote image and file URLs can be downloaded and imported.
- Preview supported files through a running [QuickLook](https://github.com/QL-Win/QuickLook) instance by pressing Space.

### Widget groups and desktop organization

- Merge file widgets into a group without changing their backing folders, then switch members from the title, mouse wheel, or cyclic Ctrl+Tab shortcut.
- Detach a member or dissolve a group safely; grouped and standalone file widgets share the same views, settings, menus, sorting, drag-and-drop, and QuickLook behavior.
- Preview desktop organization by category before moving anything, and choose whether each category creates a folder or reuses an existing widget.
- Optionally include retained folders, large files, and items beyond the quick batch, and get access-denied, in-use, changed, unavailable, or failed transfers explained separately instead of a silent skip.
- Optionally organize new desktop files after downloads, extraction, and same-path replacements reach a stable state, with a configurable dwell from real-time to 12 hours.

### Todo and Quick Capture

- Work in responsive Todo and Quick Capture list/detail layouts that switch between single- and dual-pane modes, with an adjustable master pane on wide widgets.
- Track tasks with due dates, reminders, recurrence, color markers, Markdown notes, multi-item attachments, filters, and batch actions.
- Save reusable text, links, images, and files in Quick Capture with pinning, paper styles, Markdown editing and preview, removable attachments, and focused editing.
- Keep attachment files linked to their original location or copy them into Folio-managed storage.

### Desktop search

- Search files, folders, applications, settings, notes, and todos from one popup or search widget.
- File results come from Everything's existing local index over IPC and merge with Folio content in the same window, without a duplicate file index on Folio's side.
- Everything is detected or launched from Settings, where you can choose its executable, see connection and permission status, opt into advanced syntax, and filter low-value system and cache paths. Everything itself is not bundled and must be installed separately.
- Use configurable filters, sortable detail columns, result limits, history, favorites, and a global search hotkey.
- Select multiple rows with Ctrl or Shift, drag a selection rectangle with edge auto-scroll, and apply batch actions to the result set.
- Receive staged incremental results while individual providers stay isolated from one another when a source fails.
- The popup shell is warmed during idle time so a widget click can show and focus it first, while recommendations and icons recover in the background. A search window left hidden long enough can release its visual tree; disabling Search releases the complete search runtime.

### Glance, weather, and music

- Glance keeps the date, weekday, lunar calendar, solar terms, and festivals visible, with your own background image or rotation and an independent image transparency control.
- View current conditions plus hourly and multi-day forecasts with MSN Weather and automatic Open-Meteo fallback.
- Choose a theme-aware Standard weather skin or the richer condition-based skin, and pick one of four bundled weather icon styles — Fluent, Folio line-art, Meteocons Flat, and Meteocons Line — that render identically on Windows 10 and 11. Responsive Day and Week views adapt across widget sizes; startup shows a fresh cached forecast immediately and keeps refresh work off the interaction path.
- Control the active Windows media session, playback mode, progress, and system volume from the music widget, or switch between available media sessions and follow the system-selected source.
- Use responsive cover, controls, record, and compact layouts with optional album-color ambience.

### Capsule mode and native Windows behavior

- Collapse widgets into smart capsules with click-to-toggle or hover-to-expand behavior; the expansion choice is the main capsule control, with ready-made hover presets.
- Show key information, a short summary, or only an icon and title; hide sensitive Todo and Quick Capture text while collapsed.
- Arrange capsules independently or combine them into a movable, ordered bar.
- A hover-expanded capsule or group stays open while you use a stack popover, context menu, drag operation, title editor, or close confirmation, and collapses only after the interaction ends and the pointer has left.
- Raise or hide all widgets from the tray, F7, double Ctrl, Alt+Space, Win+Space, a single Win-key tap, a custom shortcut captured with a PowerToys-style recorder that safely intercepts system chords mid-recording, or an optional double-click on a blank desktop area. Reserved Windows combinations warn about their system-side effect before you enable them, and modifier-only or incomplete taps are ignored.
- Quick Reveal temporarily shows widgets above other windows without permanently changing their desktop-layer behavior, and keeps the first activating click instead of losing it.
- Serialized repeated-toggle handling and recovery cover display, DPI, sleep, and Explorer changes.
- Customize Mica/acrylic materials, opacity, DWM corners, animation, title bars, icon size, and text size. Swap any widget's icon for an emoji or a local image, give it its own background image with fit and dim controls, choose global background modes (follow the material, one unified image, or a panorama where each widget frames its own slice of the image by its position on the desktop), and pick border styles with an optional text shadow. Widget text and monochrome controls can follow the app theme or use light, dark, custom, and per-widget colors, with an optional text edge treatment.

### Layout, displays, and performance

- Widgets belong to their display. Drag a widget to a screen and that screen becomes its home; every combination of connected displays keeps its own arrangement. Unplug a display and, after a grace period, its widgets relocate proportionally to a remaining screen or collapse into capsules; plug it back in and every widget returns to its exact spot. A first-seen combination seeds onto the most similar display instead of piling onto the primary.
- Windows-side display changes leave placed widgets where they are: switching the primary display, resolution and scale changes, monitor rearranging, lock-screen and sleep re-enumerations, and full-screen games that change the resolution. Only widgets set to always follow the main display move.
- A Displays page in Settings previews the arrangement with per-screen widget lists, flashes a number on each screen to identify it, pins every widget to the current layout in one click, and sets a default display for new widgets. Widgets and groups can also bind to a display from the context menu — bindings follow display hardware identity and survive sleep, reconnects, and Windows renumbering. "Move all widgets to this display" maps positions proportionally, shows friendly device names, and is undoable.
- A replacement or differently scaled monitor receives a proportional in-bounds layout instead of leaving widgets off-screen.
- Hold Ctrl while dragging a widget title to move every eligible widget on the current display as one bounded group. Snapping works while moving as well as resizing, with a configurable gap and screen-edge protection.
- Settings → General offers Balanced, Resource saver, or Custom performance modes. Custom controls hidden-widget cache cleanup, visible-idle cleanup, transient-window release, icon/thumbnail/image cache budget, and individual continuous animations such as text marquee, vinyl rotation, Glance image rotation, and capsule effects.
- Hidden and inactive widgets release recreatable UI surfaces, decoded images, icons, and thumbnails according to the selected policy, while process-wide WinRT settings reuse, shared brushes, cached window factories, and targeted list updates keep the hot paths quiet. Animation pacing adapts to the current display's refresh rate, with extra frame-pacing and backdrop safeguards on Windows 10.
- Startup waits for Explorer's desktop icon host to stabilize before attaching desktop-layer widgets, so widget restoration does not disturb Windows' own icon-position recovery. If the managed storage drive is temporarily disconnected, widgets stay intact and recover once it returns.

### Updates, backup, and diagnostics

- Folio notices a new version within minutes, downloads it in the background, shows a short notice, then installs it and restarts. Choose **Later** to wait an hour, or turn off **Updates → Automatic updates** in Settings to choose the time yourself.
- Only updates signed with Folio's own update key are offered or installed. Upgrades reuse and lock the existing installation path instead of creating a second copy.
- Back up and restore settings locally, or back up todos, quick captures, and widget styles to your own WebDAV server on a schedule; passwords live in Windows Credential Manager, each data domain toggles independently, and remote snapshots can be browsed and restored in merge or snapshot-faithful mode.
- Export a privacy-filtered diagnostics package for troubleshooting.
- Recover settings from resilient snapshots, flush pending changes during shutdown, and report save failures instead of silently reverting to defaults.

## What's new in 1.6.2

- **Updates install over metered Wi-Fi** too. Mobile data is still never used.
- **The update message appears again** in English.

See the [1.6.2 release notes](docs/releases/v1.6.2.md).

## What's new in 1.6.1

- **Updates install within minutes**, after a notice with a 20-second countdown.
- **An Updates button in Settings** with the version, the automatic setting, and the news.
- **A What's new screen** with pictures after every update.

See the [1.6.1 release notes](docs/releases/v1.6.1.md).

## What's new in 1.6.0

- **Items stay in place.** A widget shows the file, folder, or app itself. Nothing is copied, and its path does not change.
- **Hide desktop icons** from the tray menu. File Explorer still lists the files.
- **Automatic, signed updates** in the background.
- **Lower memory use** while Folio is idle.

Read the complete [changelog](CHANGELOG.md) or the [1.6.0 release notes](docs/releases/v1.6.0.md).

## What's new in 1.5.9

- **Korean language support.** The interface, installer, and first-run experience now ship in Korean alongside the existing 12 languages.
- **Windows 11-native right-click menus.** A single column of inline-icon rows in Explorer's classic order, an "Open with" submenu with real associated apps (UWP included), "New"/"View"/"Sort by" submenus on the blank area, and native ZIP compress/extract.
- **A calmer, more capable updater** — background downloads that skip metered connections, actionable update-toast buttons, and release notes that open automatically after an update.
- **A recovery offer after a configuration wipe**, a clear notice on fully elevated desktops, and a hideable tray icon.
- **Steadier widgets.** Positions survive display-topology changes, edge-docked bars no longer jump to a corner on reveal, group-tab capsules expand promptly on re-entry, expanded widgets can shrink twice as small, and the todo color submenu no longer crash-closes the app on Windows 11 25H2.

Read the complete [changelog](CHANGELOG.md) or the [1.5.9 release notes](docs/releases/v1.5.9.md).

## What's new in 1.5.8

- **More accurate administrator notices.** The "running as administrator" notice now appears only when Folio runs above the shell, so fully elevated desktops (company-managed machines included) no longer see it. The notice closes the elevated instance in one click and provides the steps to restart with normal privileges, and one-click updates no longer restart the app as administrator.
- **Graceful under an elevated Explorer.** When Explorer itself runs elevated, Folio stays reachable — the reveal hotkey and settings keep working, an explanatory notice replaces the silent English failure box, and diagnostics learn to detect a shortcut's "Run as administrator" flag.
- **Maintenance wave.** Todo-widget drags no longer crash; switching groups no longer loses stacked-member icons; cutting a subfolder and pasting it back no longer hangs; auto-organization rules survive restarts; a crashing desktop no longer drags Folio into a logon restart loop.

Read the complete [changelog](CHANGELOG.md) or the [1.5.8 release notes](docs/releases/v1.5.8.md).

## What's new in 1.5.7

- **Exit reliability.** Quitting from the tray now always ends the process — on machines where the system's exit handshake stalls (typically UAC fully disabled with an elevated Explorer), a leftover background process used to linger, slowly eat memory, and hold the right-click menu proxy alive beside it.
- **Windows 10 polish.** The "drag out" card under File widgets → drag-and-drop behavior shows its title and question-mark tip again, and its Windows 10 explanation renders in the description area instead of deforming the card or spilling outside it on scaled windows; long helper texts in other settings cards are width-capped the same way.
- **Themed dialogs, clickable rows.** The desktop-organization abandon dialog, preview cards, and hotkey recorder follow the app's theme override again, and desktop-organization rule rows respond to clicks once more.

Read the complete [changelog](CHANGELOG.md) or the [1.5.7 release notes](docs/releases/v1.5.7.md).

## What's new in 1.5.6

- **Widgets belong to their display.** Drag a widget to a screen and that screen becomes its home; every combination of connected displays keeps its own layout, an unplugged screen's widgets collapse or relocate gracefully, and everything returns to its exact spot when it reconnects. A new Displays page in Settings identifies screens, pins layouts in one click, and sets a default screen for new widgets.
- **Layouts that survive scale changes.** Widgets remember their size and anchor against each display's reference frame, so switching between 1080p and 4K — or dropping into a remote session — reflows the arrangement instead of leaving oversized widgets adrift in whitespace.
- **Restores adapt to the machine.** A backup restored onto another PC or Windows account re-registers its startup entry and moves its account-local folders to the current user, and the restore notice says what it did.
- **Dress up your widgets.** Swap any widget's icon for an emoji or a local image, give widgets their own backgrounds, choose global background modes (material, unified image, or a panorama where each widget frames its own slice of the image), and add border styles and a text shadow.
- **Quieter, safer starts.** Start silently with Windows and summon everything back from the tray or hotkey; an elevated launch explains itself and restarts at normal privileges in one click; migrating files into managed storage is now a verified copy-first flow that never auto-deletes the source.
- **More polish.** Four bundled weather icon styles, PowerToys-style hotkey recording, undoable "move all widgets to this display", and a reorganized Settings window with accordions.
- **File-safety hardening.** A pre-release audit round closed every reachable data-loss path it found: full restores can no longer apply unconfirmed, deleting search results follows the Windows confirmation even on volumes without a Recycle Bin, network-drive widget folders no longer bypass the bin, attachment removal only ever touches managed copies, and a failed move-back keeps the widget intact with a clear message.
- **Platform.** Windows App Runtime 2.5.1; the minimum supported Windows 10 build is now 19041 (version 2004).

Read the complete [changelog](CHANGELOG.md) or the [1.5.6 release notes](docs/releases/v1.5.6.md).

## Widget menus

![Folio's Apps widget with its three-dot menu and Widget style submenu open](docs/images/screenshots/en-us/folio-widget-menus.jpg)

[Watch the widget menus demo](https://mrfost07.github.io/folio/#widget-menus)

## Local-first data and privacy

Folio does not require an account or cloud synchronization. Widget configuration, todos, quick notes, search history, layouts, and managed files are stored locally; the optional WebDAV backup, when you configure it, only ever contacts your own server.

Some actions intentionally use the network:

- Weather requests use MSN Weather or Open-Meteo.
- Update checks contact the Folio update endpoint or GitHub Releases.
- Folio 1.4.8 and later Full installers carry the matching Windows App Runtime; older Direct installers download a missing runtime when needed.
- A remote URL dragged from a browser is downloaded only when you import it.

Capsule privacy mode hides selected text in the collapsed presentation; it is a presentation control, not file encryption.

## System requirements

- Windows 10 version 2004 (build 19041) or later; Windows 11 version 22H2 or later for the full visual treatment. Older Windows 10 releases past end of servicing (2004/20H2/21H1) still install and run, but upgrading to 22H2 or later is recommended.
- x64 or ARM64 processor matching the installer.
- Windows App Runtime 2.5.1. Folio 1.4.8 and later Full installers include a private matching runtime, and Native AOT requires no separate .NET 10 runtime.

On Windows 10, unsupported materials, rounded corners, and some animations automatically fall back to compatible visuals; file sync, drag-and-drop, and core widget behavior are validated against the compatibility floor.

## Installation, updates, and removal

Folio uses an Inno Setup installer and installs for the current user by default. Overwrite installation preserves app settings, widget configuration, and managed storage. Older administrator-level installations under Program Files are migrated to avoid elevated-process drag-and-drop restrictions. If Folio itself is launched as administrator, it explains that drag and drop with Explorer is blocked and offers a one-click restart at normal privileges; autostart instances restart themselves automatically.

Startup launch is tray-first and can start silently, keeping widgets hidden until the first tray click, hotkey, or app activation. If Folio is already running, a second startup instance exits instead of opening another settings window.

Auto-start uses a per-user Run entry, so Folio appears in **Settings → Apps → Startup**. Legacy scheduled-task registrations migrate automatically when it is safe to do so, and disabling Folio from Windows is reflected by the in-app switch.

Uninstall offers explicit choices to keep application data or permanently remove it. The direct-edition uninstaller detects a possibly-installed Microsoft Store edition and conservatively keeps app data in that case. Permanent removal clears `%LocalAppData%\Folio`, `%LocalAppData%\Folio-Recovery`, temporary files, and Folio-owned registration data; user files in the managed storage path are always preserved. Silent uninstall keeps application data unless an administrator explicitly supplies `/PURGEUSERDATA`.

## FAQ

### Is Folio a Windows desktop replacement?

No. Explorer remains the desktop shell, and files remain normal files and folders. Folio adds independently managed widgets above the existing desktop.

### Where does Folio store data?

- App settings and widget data: `%LocalAppData%\Folio\data`
- New-user managed storage: a fixed non-system drive with enough free space when available, such as `D:\Folio\username`; otherwise `%UserProfile%\Folio`

Both locations can be backed up from Folio settings.

### Which installer should I choose?

Choose x64 for almost all Intel and AMD Windows PCs. Choose ARM64 for native Windows on ARM devices such as Snapdragon PCs. Check **Settings → System → About → System type** if unsure.

### Why can the installer need the internet?

The currently published 1.4.7 and earlier Direct installers can download a missing Windows App Runtime. Starting with 1.4.8, the standard x64 and ARM64 Full installers bundle the matching private runtime and can install offline; Native AOT needs no separate .NET runtime.

### Does disabling a feature widget remove its data?

No. Disabling a feature closes its UI and releases runtime resources, while its saved configuration remains available for the next time you enable it.

## Build from source

Development requires the .NET 10 SDK and a Windows 11 environment. Visual Studio with the Windows App SDK workload is recommended. The Rust toolchain pinned by `rust-toolchain.toml` is required when publishing with `-p:FolioRustNative=true`, which is what shipping builds use for the shortcut, system volume, Quick Access, Recycle Bin, and Explorer Shell native paths.

Restore, test, and build the x64 Debug version:

```powershell
dotnet restore .\Folio.sln -p:Platform=x64
dotnet test .\tests\Folio.Tests\Folio.Tests.csproj --configuration Debug --no-restore -p:Platform=x64 -v:minimal
dotnet build .\src\Folio\Folio.csproj --configuration Debug --no-restore -p:Platform=x64 -v:minimal
```

`scripts\publish-aot-retail.ps1` is the authoritative path for retail packages. It produces a Full Native AOT payload with private Windows App Runtime components, builds the matching Rust DLL, generates the install manifest used for safe upgrades, and audits the produced binaries:

```powershell
.\scripts\publish-aot-retail.ps1 -Platform x64
.\scripts\publish-aot-retail.ps1 -Platform ARM64
```

The publish output is self-contained for both .NET Native AOT and Windows App SDK deployment. Do not replace this script with a bare `dotnet publish`: the installer requires the generated `Folio.InstallManifest.txt` to remove files owned by older payloads without touching user-created files.

With Inno Setup 6 or newer installed, compile the standard-named offline installers:

```powershell
ISCC.exe /DFolioNativeAot=1 /DFolioBundledRuntime=1 /DMyAppReleaseDir=..\.artifacts\aot-retail\win-x64\publish .\installer\Folio.iss
ISCC.exe /DFolioNativeAot=1 /DFolioBundledRuntime=1 /DMyAppReleaseDir=..\.artifacts\aot-retail\win-arm64\publish .\installer\Folio.arm64.iss
```

Expected outputs:

```text
Output\Folio_Setup_1.6.2_x64.exe
Output\Folio_Setup_1.6.2_arm64.exe
```

See [Publishing a release](docs/publishing.md) for the build on GitHub and the update signature.

## Project layout

```text
src\Folio                 WinUI 3 application (widget shell, services, views)
src\Folio.Updater         direct-release updater helper
native                      Rust native layer, Shell ABI, and thumbnail proxy
tests\Folio.Tests         service, policy, and AOT contract tests
scripts                     build, publish, audit, and memory measurement scripts
installer                   x64/ARM64 Inno Setup scripts
docs\architecture           current architecture, native ABI contracts, AOT stages
docs\articles              product articles and tutorials
docs\images                 README and release imagery
docs\releases               release copy and test checklists
.github\workflows           CI, ARM64 runtime, and distribution audits
```

## Feedback and localization

Folio is maintained by Mark Renier B. Fostanes. Bug reports, feature requests, translation feedback, and UI feedback are welcome through [GitHub Issues](https://github.com/mrfost07/Folio/issues).

Visit the [Folio website](https://mrfost07.github.io/folio/) or use the contact information in the app's About page.

## Maintainer, upstream, and license

- Folio maintainer: Mark Renier B. Fostanes (mrfost07)
- Contact: mfostanes@ssct.edu.ph
- Repository: <https://github.com/mrfost07/Folio>
- License: [GPL-3.0-only](LICENSE)

Folio is a modified distribution of [DeskBox](https://github.com/Tianyu199509/DeskBox) by Tianyu199509 and its contributors, first published as Folio on November 23, 2026. The original Brazilian Portuguese localization was contributed upstream by [@magisph](https://github.com/magisph). The inherited code and Folio modifications are distributed under GPL-3.0-only.


## Star history

If Folio helps you, a star ⭐ is a big encouragement for this solo project.

[![Star History Chart](https://api.star-history.com/svg?repos=mrfost07/Folio&type=Date)](https://star-history.com/#mrfost07/Folio&Date)
