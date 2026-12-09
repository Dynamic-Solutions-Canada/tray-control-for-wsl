> **Scope:** Building, checking and installing Tray Control for WSL, and where it stores data.
> **Governs:** `Directory.Build.props`, `package.json`, `windows-build.json`, `WslMonitorMSIX/**`

# Tray Control for WSL development

## Prerequisites

- WSL with this repository cloned inside it, including submodules: clone with `--recurse-submodules`, or run `git submodule update --init` (the app builds on `external/winui-app-kit` and `external/promo`).
- [lefthook](https://lefthook.dev) for the git hooks in `lefthook.yml`: run `lefthook install` once after cloning. Its secrets check is the kit's `scripts/devkit precommit`, which needs Node 22.12 or later, below 25, and installs its pinned tools inside the kit on first use.
- Node.js for the root `npm run` commands, and Python 3 for the catalog check.
- The [shared Windows build tools](https://github.com/Dynamic-Solutions-Canada/windows-build-tools), which run the Windows build from WSL and document their own Windows-side requirements, the disposable Windows TEMP copy and the local build VM.

## Build and install

Run these from the repository root in WSL:

| Command | What it does | What it proves |
| --- | --- | --- |
| `npm run verify:desktop` | Debug compile on Windows | The app compiles, XAML included |
| `npm run package:desktop:dev` | Signed dev MSIX | The package builds; not that it installs or runs |
| `npm run install:desktop -- --store-identity` | Builds a Store-identity bundle, installs it over the Store copy and launches it (only for an update-over-Store test; see below) | That it installs and starts; check behaviour in the app |
| `npm run install:desktop` | Builds the separate dev-identity MSIX and launches it (one-off tests only) | That it installs and starts |
| `npm run package:desktop` | Unsigned Store MSIX | The Store package builds, with manifest text resolved for every language |

Signed dev builds (`package:desktop:dev`, `install:desktop`) install under the separate dev identity `TechnicallyReal.WslMonitor`, so they never replace a Store install; `npm run install:desktop -- --store-identity` builds a signed bundle with the Store identity, signed with the windows-build-tools dev key made for the Store publisher (`store_publisher` in `windows-build.json`, `CN=B55B96A5-F10C-49D3-8D0B-7260EDBE7625`), and installs it over the Store copy (Windows rejects a plain MSIX over an installed bundle). Use it only when an update-over-Store test is asked for: the Store never updates a developer-signed package under its identity again, and getting back means uninstalling, which deletes the app's settings (back up `settings.json` and `protected-home-assistant.dat` from the package's `LocalCache\Roaming\WslMonitor` first, then reinstall from the Store and restore them). The usual way to try a build is the dev identity: stop the running Store copy (its processes only), `npm run install:desktop`, test, then remove the dev package (`Get-AppxPackage TechnicallyReal.WslMonitor | Remove-AppxPackage`) and start the Store copy again. `npm run package:desktop` keeps the Store identity, `DynamicSolutionsCA.WSLMonitor`, for upload. Never uninstall to get past an update error.

Packaging runs winui-app-kit's `build/build-msix.ps1`, configured by `windows-build.json` (the manifest folder, the dev and Store identities, and `manifest_strings`, which writes the manifest's translated text from the catalogs). `<Version>` in `Directory.Build.props` is the only version source. Dev builds raise the revision only in the staged copy, so the tracked version changes only for a release.

The app icon and MSIX images come from the SVG masters in `assets/brand/` (`icon.svg`, and `icon-mono.svg` for the light taskbar), sized by devkit through `npm run icons`, which writes `WslMonitorMSIX/Images/`, `WslMonitor/Resources/WslMonitor.ico` and `.png`, and `assets/generated/` (the README, website and promo icon). The output is committed; never edit it by hand.

## Checks

`npm run validate` is the Linux gate. It runs, in order:

- `npm run format:check`: every C# project outside `external/` matches the root `.editorconfig`, which is winui-app-kit's file copied unchanged from the tag the app pins; never hand-edit it. `npm run format` rewrites the files.
- `npm run notices`: the kit's notices generator (HYG-3), run on the last restore (`format:check` restores first). It writes a preview to `.artifacts/THIRD-PARTY-NOTICES.txt` and fails when a package's licence can't be shipped; the packaging script writes the real file into every package, so nothing is committed. The About page's link opens that bundled copy.
- `npm run check:gitignore`: `.gitignore` ends with winui-app-kit's shared block, unchanged.
- `npm run check:icons`: the committed app icons (`WslMonitorMSIX/Images/`, the `.ico` and `.png` and `assets/generated/`) are exactly what devkit makes from the masters in `assets/brand/`. After changing a master, run `npm run icons` and commit the output. It needs Node 22.12 or later, below 25.
- `npm run check:l10n`: winui-app-kit's catalog check, set up by the `localization` block in `windows-build.json`. Every catalog has the same keys and `{{placeholders}}`, every key is used and every used key exists, no text contains an em dash, the app defines no `kit.` key, and the manifest languages match the family's list.
- `npm run check:listing`: the Store listing text and the current version's release notes fit the Store's limits and match the README tagline.
- `npm run check:screenshots`: the Store screenshots in `store-assets/microsoft/screenshots/` are winui-app-kit's renders of the raw test-VM captures in `store-assets/raw/microsoft/` (dark, 100% scale, window effects, the dark wallpaper, each with its `.json` sidecar), and their captions match `listings.json`. `npm run shots:render` re-crops them after a recapture; see `store-assets/README.md`.
- `npm run check:hero`: the generated first Store screenshot in each listing locale is exactly what devkit draws from the tray list capture, the icon and the `heroHeadline` and `heroSubline` in `listings.json`. After changing any of them, run `npm run hero` and commit the output. The first run downloads devkit's pinned fonts (about 27 MB) into the user's cache.
- `npm test`: every portable harness under `tests/`, found by winui-app-kit's `scripts/run-tests` without a hand-kept list. Each has a README saying what it covers and does not prove: the distro state rules, the settings file (the kit's real store and this app's schema steps, against real files), the flyout's VM usage figures (CPU share, history, limits and `.wslconfig` sizes), and the Home Assistant switch rules (keys, object ids, positions, and what a command does in each state).

Formatting and tests run through winui-app-kit's `scripts/dotnet`, which uses the .NET SDK pinned in `global.json` when it is installed and otherwise its Docker image, capped at 3 GB (`KIT_DOTNET_MEMORY`). Run them as a non-root user. Run `npm run validate` and `npm run verify:desktop` before finishing a change.

### CI

`ci.yml` runs `npm run validate` on Linux for every push to `main` and every pull request. It also compiles the app on Windows for x64 and ARM64 (Debug, the same compile as `verify:desktop`) when app source, packaging, submodules or build configuration changed. `codeql.yml` scans the C# code and the workflows on each push, each pull request and weekly, leaving out `external/`. Dependabot proposes grouped NuGet and GitHub Actions updates weekly; the Windows App SDK and NLog move with winui-app-kit instead.

### Manual checks in the installed app

The harness cannot see the screen, WSL or Windows. Before a release, install the dev-identity build (`npm run install:desktop`, with the Store copy stopped) and check:

- The tray icon: no dot with nothing running, amber while a distro starts or stops, green once one runs; the tooltip summary.
- Click and double-click both open the flyout once; it lists the distros with Start or Stop, and Details opens the window.
- With a WSL 2 distro running, the flyout's CPU and memory cards appear at once, the CPU figure follows within half a second, and the sparkline grows from the right while it stays open. The figures roughly match Task Manager's `vmmemWSL` row (CPU here is a share of the processors WSL may use), and the memory limit matches `.wslconfig` (or half the PC's memory). With only WSL 1 distros, or none, running, the cards are hidden.
- Start a stopped distro; it shows Starting, then Running.
- Stop asks for a second click (red "Stop?" for 4 seconds) and a double-click does not stop it. A systemd distro stops cleanly; Force stop appears only after the clean stop fails or times out.
- Shut down WSL from the flyout (two clicks) and from the Overview page (dialog); a distro that will not stop cleanly makes it ask before forcing.
- The Overview page's idle timeout explanation matches `%UserProfile%\.wslconfig`.
- Home Assistant (needs a Home Assistant on the same network, and a distro that isn't the one doing the testing): turning it on shows "Listening on port 6721" (or another port when that one is taken) and a key; Home Assistant discovers the PC under Settings, Devices & services and connects with the key. Each shown distro is a switch, on starts it and off stops it cleanly, and the flyout follows. "WSL running", "VM CPU" and "VM memory" update about every 10 seconds while connected. "Shut down WSL" stops every distro and WSL without forcing any. A Public network shows the warning. Turning it off stops discovery and the connection.
- Settings: start at sign-in, Docker Desktop's distros, theme, and a language change that relabels the flyout, the window and the tray tooltip without reopening them. Reset settings asks first, then puts theme, language and Docker distros back to their defaults without changing Start with Windows.
- Settings from an earlier version survive the update, and a second launch opens the window of the copy already running instead of starting another.
- Exit from the tray menu removes the tray icon and ends the app at once, without a pause, and the log for that run ends with "Exit requested" and has no "Orderly shutdown took longer" warning.
- About: the identity card with the icon and version, Check for updates (opens the Store's updates page when installed from a package), each link, and "Open logs folder" opening the folder with the current log.
- A settings file that can't be read (replace `settings.json` with text that isn't JSON, then start the app): the window opens on Settings with the "settings were reset" notice naming the `.bad` backup, also when started at sign-in.
- Light, dark and high contrast.

## Releases

Releases follow the `release` skill ([.agents/skills/release/SKILL.md](../.agents/skills/release/SKILL.md)). In short:

1. Write the notes for the new version as user-facing bullets in `release-notes/<version>.md`, plus one translated file per other wording catalog, and get them approved before anything else changes.
2. Set `<Version>` in `Directory.Build.props`, run `npm run validate` and `npm run verify:desktop`, and commit the version and notes together as `Bump version to v<version>`.
3. Tag `v<version>` (annotated) and push the branch and tag together.
4. The "Build and Package" workflow (`build-msix.yml`) runs the gate, builds x64 and ARM64 packages as a check, and creates the GitHub Release from the notes. The Release carries no package: Tray Control for WSL is a paid Microsoft Store app, so the Store is the only download.
5. The same tag runs "Publish to Microsoft Store" (`store-publish.yml`): the gate, then winui-app-kit's reusable Store workflow builds both architectures, uploads them to Partner Center with each locale's "What's new" from the notes files, and stops at a draft (REL-7). Its summary names the draft ID.
6. Submitting the draft for certification is a separate, deliberate step: run "Publish to Microsoft Store" manually on the same tag with `submit_draft` set to that ID and `no_commit` unchecked. A manual run with `dry_run` checks everything without any Store call.

The app is reserved as `DynamicSolutionsCA.WSLMonitor` (Store ID 9MTQWTX87B8J), paid at Tier1012, and published in the Microsoft Store. `credential-expiry.yml` fails weekly from 60 days before the Store secret expires (the organisation variable `STORE_SECRET_EXPIRES`). Both Store workflows call the kit's reusable ones; their `uses:` tag must equal the `external/winui-app-kit` pin.

The Store listing text is in `store-assets/microsoft/listings.json`, with its limits, the claims it must keep true and the console-only fields in [listings.md](../store-assets/microsoft/listings.md). `npm run check:listing` checks it and the current version's notes.

## Where the app stores data

Tray Control for WSL collects no telemetry or crash reports. It reads WSL's distro list from the registry (`HKCU\Software\Microsoft\Windows\CurrentVersion\Lxss`) and `%UserProfile%\.wslconfig`, and never edits either file or key directly. Starting and stopping distros goes through `wsl.exe`.

The app makes two network requests, both only when the user acts, and sends nothing about the user or their distros. It also accepts connections when the user turns on Home Assistant control, as the last item says:

- **"Our other apps":** when the page opens, it downloads the app catalogue (`apps.json`) and its icons from the apps-promo repository on GitHub (`raw.githubusercontent.com`), so GitHub sees the request's IP address.
- **Check for updates (About page):** a packaged install opens the Microsoft Store's updates page and makes no request itself. A copy run without a package asks this repo's GitHub Releases (`api.github.com`) for the latest version.
- **Home Assistant control (Settings, off by default):** while on, the app announces the PC on the local network over mDNS (`_esphomelib._tcp`) and accepts Home Assistant's connections on its port (6721, or a free one Windows picks when that is taken), every one encrypted with the key shown in Settings. Over it, Home Assistant reads the shown distros' names and whether they run, the WSL VM's CPU and memory (read about every 10 seconds only while Home Assistant is connected), and can start and stop distros. Nothing goes to the internet. The package's firewall rule opens those ports for this app only, on private and domain networks only.

The About page's links (source, privacy policy, support, licence) open in the browser, and its third-party notices link opens the bundled file in the default text app, only when clicked.

One action changes a system setting outside the app: "Make default" on a distro's page runs `wsl --set-default`, which changes WSL's default distro for every program, not just this app. It stays changed after uninstall.

It writes:

| What | Where | After uninstall |
| --- | --- | --- |
| Settings (`settings.json`) | `%AppData%\WslMonitor\` | Removed, see below |
| Settings backups: `settings.json.v<version>.bak` before an upgrade, `.bad` for an unreadable file, `.<time>.reset` after Reset settings | `%AppData%\WslMonitor\` | Removed, see below |
| Logs (`logs.<start time>.txt`, the last few kept) | `%AppData%\WslMonitor\` | Removed, see below |
| Home Assistant pairing: the encryption key, the device id Home Assistant knows the PC by, and the port (`protected-home-assistant.dat`, encrypted to the Windows user; written the first time Home Assistant control is turned on, and kept by Reset settings) | `%AppData%\WslMonitor\` | Removed, see below |
| Start at sign-in | The package's startup task | Removed with the package |
| Firewall rule for Home Assistant control (inbound TCP 6720 to 6729 and 49152 to 65535, this app only, private and domain networks) | The package | Removed with the package |
| "Our other apps" cache (`apps.json` and icons) | The package's `LocalState\PromotedApps\` | Removed with the package |

Every install, including dev installs from `install:desktop`, is an MSIX package, so Windows redirects `%AppData%\WslMonitor\` into the package's own data folder and deletes it on uninstall. The About page's "Open logs folder" opens the real location. A copy run without a package (straight from a build output folder) writes to the real `%AppData%\WslMonitor\`, keeps the promo cache in `%LocalAppData%\TechnicallyReal\PromotedApps\` and, for start at sign-in, sets a `HKCU\...\CurrentVersion\Run` value; all three remain until removed by hand. A packaged copy removes such Run values when it starts.

Windows redirects only folders the packaged app creates itself: if `%AppData%\WslMonitor\` already existed when the package was first installed (from a copy run without a package), the packaged app keeps using the real folder, and it remains after uninstall. DisplaySwitchr saw this on 2026-11-16; it applies to this app the same way.

This list has not yet been confirmed against a real uninstall.

There is nothing to back up or export beyond `settings.json`; the promo cache is downloaded again when needed, and a lost Home Assistant pairing is replaced by a new one (Home Assistant then asks for the new key). Reset settings (Settings page) starts again from the defaults and keeps the old file as a `.reset` backup. To delete all data, uninstall the app.
