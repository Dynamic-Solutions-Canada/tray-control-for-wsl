# Tray Control for WSL: Agent Instructions

Tray Control for WSL is a resident WinUI 3 tray app for Windows users of WSL: it shows which WSL distros are running and starts or stops them. It ships as an MSIX (`WslMonitorMSIX/`) built from WSL through the shared Windows build bridge. The tray, flyout, settings-file, startup and theme plumbing come from the shared WinUI App Kit submodule at `external/winui-app-kit`, and the "Our other apps" page from the apps-promo submodule at `external/promo`.

## Standards

This repo follows the shared standards at https://github.com/Dynamic-Solutions-Canada/app-standards. Read the index for this stack, https://github.com/Dynamic-Solutions-Canada/app-standards/blob/main/stacks/windows.md, then the topic file for the area you are changing. Where this file differs from the standards, this file wins and says why.

## Architecture

| Area | Files |
|---|---|
| Host (the kit's `HostWindow`, started by `AppBootstrap`; owns tray + service) | `App.xaml.cs`, `MainWindow.xaml(.cs)` |
| Tray flyout | `Windows/DistroFlyout.xaml(.cs)` |
| Flyout's VM CPU and memory cards; their sampling, readings and maths | `Controls/VmUsageStrip.xaml(.cs)`, `Services/WslVmUsageSampler.cs`, `Services/WslVmProcess.cs`, `Services/WslVmUsage.cs` |
| Tray icon artwork (idle / running / changing) | `Classes/TrayIconRenderer.cs` |
| Full window (Overview, distro pages, Settings) | `DetailsWindow.xaml(.cs)`, `Pages/*`; live pages derive from `Pages/LivePage.cs` |
| About (the kit's page); the repo and privacy URL, named once | `Classes/AboutContent.cs` |
| Distro model and state | `Models/Distro.cs` |
| Shared distro UI (list, row, Terminal and Files shortcuts, Start/Stop button, labels, Stop policy) | `Controls/Distro*.cs` |
| Two-click confirmation, its red armed look; flyout shutdown button | `Controls/ClickConfirmation.cs`, `Controls/ConfirmButtonLook.cs`, `Controls/ShutdownButton.cs` |
| Page styles and Settings rows | The kit's shared XAML (`Styles.xaml` merged in `App.xaml`) |
| Polling, state machine, actions | `Services/WslMonitorService.cs` |
| Home Assistant control: the app's entities and what their commands do (the kit's `EspHomeHost` owns the connection); the switch rules | `Services/HomeAssistantBridge.cs`, `Services/HomeAssistantPolicy.cs`; the kit's `HomeAssistantSetting` row on `Pages/GeneralPage` |
| `wsl.exe` calls | `Services/WslCli.cs` |
| Distro list and details (HKCU `...\Lxss`); WSL 1 or 2 from a registration's flags | `Services/WslRegistry.cs`, `Services/WslDistroFlags.cs` |
| `.wslconfig` idle timeouts and VM limits | `Services/WslConfigFile.cs` |
| Settings (the kit's versioned store, with Reset) | `ViewModels/UserSettings.cs`, `Classes/SettingsManager.cs`, `Classes/SettingsMigrations.cs` |
| Interface text (9 languages) | `Localization/Catalogs/*.json`, `Classes/AppLanguages.cs` |
| "Our other apps" page | `external/promo` submodule, imported in the csproj |

## Behaviour

- **Tray click or double-click** opens the flyout: one row per distro with Terminal and Files shortcuts and Start / Stop, and a Details button. The shortcuts (also on Overview rows and each distro's page) start a stopped distro, but are disabled while it is stopping or busy and during Shut down WSL. Double-click deliberately does the same as a click.
- **VM usage** (flyout, above the rows): the WSL 2 VM's CPU, as a share of the processors it may use, with a one-minute sparkline, and its memory against its limit (`[wsl2] memory` and `processors` in `.wslconfig`, else WSL's defaults: half the PC's memory, every processor). Read from Windows' process snapshot of `vmmemWSL`, never from inside WSL, and sampled only while the flyout is open (each second) or Home Assistant is connected (every 10 seconds, its own history): otherwise nothing runs and no history is kept. Hidden while the VM isn't running.
- **Stop needs two clicks** (red "Stop?" for 4 s). Distros running systemd stop with `systemctl poweroff` (clean); others with `wsl --terminate`. After 2 minutes still running, the distro shows "Force stop" (also two clicks).
- **Shut down WSL** (Overview dialog, or the flyout's power button with two clicks): clean-stops every running distro in parallel, asks before forcing any that miss the limit, then `wsl --shutdown`.
- **Start** runs a no-op in the distro. Whether it stays up depends on `instanceIdleTimeout` in `%UserProfile%\.wslconfig`; the Overview page explains the current setting.
- **Home Assistant control** (Settings, off by default; TRAY-12 through the kit's `EspHomeHost`): the PC appears in Home Assistant's ESPHome integration as "Tray Control for WSL", encrypted with a key from Settings, on port 6721 or a free one when that is taken. One switch per shown distro (on starts it, off stops it cleanly: never a force stop, so a stop that times out leaves it on and Force stop stays in the app), a "WSL running" sensor and "VM CPU" and "VM memory" sensors (read every 10 s while connected), and a "Shut down WSL" button that never forces a distro. Entity names are fixed English. A distro's key comes from its registration id, but Home Assistant identifies an entity by its name, so renaming a distro gives it a new switch there. Turned on only after the first poll, so Home Assistant never reads an unread, empty list.
- Docker Desktop's `docker-desktop*` distros are hidden unless enabled, in Home Assistant too.
- Until the first poll finishes, the tray tooltip, flyout and Overview say "Checking WSL…" (`HasPolled`), never "No WSL distros are installed".

## Conventions and gotchas

- `wsl.exe` writes UTF-16 for `--list` unless `WSL_UTF8=1` (set by `WslCli`). Parse `--quiet` output, never the localized `-v` table.
- The service mutates `Distro` objects on the UI thread only and raises `Changed` only on a visible change; views rebuild on it, and pending stop confirmations are keyed per distro so rebuilds keep them.
- Never run `wsl --terminate` or `--shutdown` while testing from inside WSL: it ends the session doing the testing.
- The kit's [Gotchas](external/winui-app-kit/README.md#gotchas) apply here and are not repeated (among them the `WslMonitor.Windows` namespace shadowing). This app's identity values are the constants at the top of `MainWindow.xaml.cs` and never change.
- **Product name:** users see "Tray Control for WSL" (the rejected earlier names are in `store-assets/microsoft/listings.md`). The repo, package identity, exe, namespace, data folder `WslMonitor`, mutex, startup task id and hidden host window title "WSL Monitor Host" keep the oldest name so installs and settings carry over; never rename them.
- **Package identities:** the Store identity `DynamicSolutionsCA.WSLMonitor` and the dev identity `TechnicallyReal.WslMonitor` (DIST-3) live in the manifest and `windows-build.json`; change them together. The publishers and what `--store-identity` needs are in `docs/development.md`.
- **Every user-visible string goes through the catalogs,** in all seven, never as a `kit.` key; models and services store keys, not text, and language changes apply live without re-navigating. Details in [.agents/guides/localization.md](.agents/guides/localization.md).
- **Actions and polling:** every state change made by an action calls `Stamp(d)`; a poll that started before the latest stamp leaves that distro's state alone. Actions only write their outcome if the distro is still in the state they set. "Shut down WSL" progress lives in the service (`ShutdownStatus`) and its questions go through `DetailsWindow.ConfirmAsync`, never a specific page.
- **Packaging and icons:** winui-app-kit's `build/build-msix.ps1`, driven by `windows-build.json`, and devkit's `npm run icons` from the masters in `assets/brand/` (`icon.svg`, `icon-mono.svg`, `icons.json`); the icon output is committed and never edited by hand. Details in `docs/development.md`.

## Commands

Run from WSL with submodules initialised (`git submodule update --init`); setup is in `docs/development.md`.

| Command | Proves | Does not prove |
| --- | --- | --- |
| `npm run verify:desktop` | The app compiles on Windows (Debug), XAML included | That it packages or runs |
| `npm run package:desktop:dev` | A signed dev package builds | That it installs or runs |
| `npm run install:desktop` | The dev-identity package installs and launches (the usual way to test: stop the Store copy first, remove the dev copy and restart the Store copy afterwards) | Behaviour; check it in the running app |
| `npm run install:desktop -- --store-identity` | A build installs over the Store copy (only when an update-over-Store test is asked for; the Store never updates it again, so return to the Store build afterwards) | Behaviour |
| `npm run package:desktop` | An unsigned Store package builds, manifest strings resolved for every language | Signing; that it runs |
| `npm test` | Every harness under `tests/` passes on Linux: the distro state rules, the settings file, the VM usage figures, and the Home Assistant switch rules | What needs WSL, Windows or the installed app (see each README) |
| `npm run validate` | The Linux gate: format, notices, kit workflow tag, gitignore, icons, l10n, listing, screenshot and hero checks, then `npm test` | A Windows compile; also run `verify:desktop` |
| `npm run format` | Rewrites C# outside `external/` to the kit's style | Behaviour |

`docs/development.md` describes each check `validate` runs and the commands that rewrite generated files (`format`, `icons`, `hero`, `shots:render`). Before finishing a change, run `npm run validate` and `npm run verify:desktop`; use the `desktop` skill for builds and installs.

## Release

Use the `release` skill. A `v*` tag creates a notes-only GitHub Release (`build-msix.yml`; a paid Store app attaches no package) and uploads a Store draft (`store-publish.yml`); submitting the draft is a separate manual run, described in `docs/development.md`. The skill ends by bringing the website's Tray Control for WSL pages (product page, privacy policy, images) in line with the release and deploying them (REL-9, D-133), without waiting to be asked.

## Guidance map

| Guide, doc, or skill | Read or use when | Governs |
| --- | --- | --- |
| [docs/development.md](docs/development.md) | Building, checking, versioning, or changing where the app writes data | Build setup, data locations |
| [.agents/guides/ui-conventions.md](.agents/guides/ui-conventions.md) | Any window, page, flyout, row or card | `WslMonitor/**/*.xaml(.cs)`, `WslMonitor/Controls/**` |
| [.agents/guides/localization.md](.agents/guides/localization.md) | Any user-visible text, a language, or the language setting; what stays English; translation review status | `WslMonitor/Localization/**`, `Classes/AppLanguages.cs`, `release-notes/**` |
| [WinUI App Kit README](external/winui-app-kit/README.md) | Using any kit API or shared XAML | `external/winui-app-kit/**` (read only) |
| [Windows build tools README](https://github.com/Dynamic-Solutions-Canada/windows-build-tools) | A Windows build, install or packaging problem | `windows-build.json`, the kit's `scripts/windows-build` |
| [store-assets/microsoft/listings.md](store-assets/microsoft/listings.md), [store-assets/README.md](store-assets/README.md) | Changing Store listing text, anything a listing claim depends on, or the screenshots | `store-assets/**` |
| `desktop` skill | Building, verifying or installing locally | Local Windows builds |
| `release` skill | Cutting a release | `Directory.Build.props`, `release-notes/**`, tags |

## Keeping docs current

| What changed | Update |
| --- | --- |
| A file, service or control added, moved or removed | The Architecture table above |
| A UI pattern, shared style or control | `.agents/guides/ui-conventions.md` |
| An npm command | The Commands table above, `docs/development.md`, the `desktop` skill |
| Where the app writes data, or a new kind of data | The data table in `docs/development.md` |
| A state rule in `WslMonitorService` | Behaviour above, `tests/WslMonitor.State.Tests/` |
| How the flyout measures VM usage, or the limits it compares against | Behaviour above, `tests/WslMonitor.Usage.Tests/`, the claims in `store-assets/microsoft/listings.md` |
| What Home Assistant sees or can do | Behaviour above, `tests/WslMonitor.HomeAssistant.Tests/`, `docs/home-assistant.md`, the data and network lists in `docs/development.md`, the claims in `listings.md` |
| A workflow, or what CI runs | The CI section of `docs/development.md` |
| A setting's shape | A step in `Classes/SettingsMigrations.cs` and a scenario in `tests/WslMonitor.Settings.Tests/` |
| winui-app-kit pin bumped | The `uses:` tag in both Store workflows; the kit's `.editorconfig` if it changed, then `npm run format` |
| A language or catalog rule, or a native-speaker review | `.agents/guides/localization.md`, the `localization` block in `windows-build.json` |
| A NuGet package added, removed or updated | Nothing for the notices: the packaging script writes them; `npm run notices` (in `validate`) fails if a licence can't be shipped |
| A feature, requirement, language or privacy behaviour users can see | Behaviour above, `README.md`, `store-assets/microsoft/listings.json` and the claims in `listings.md` |
| Release workflow or packaging | The `release` skill and the Releases section of `docs/development.md` |
| A guide or skill moved or removed | The guidance map above and every skill that names it |
