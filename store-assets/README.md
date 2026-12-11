# Store assets

| Folder | Holds |
| --- | --- |
| `microsoft/listings.json`, `listings.md` | The Store listing text in every locale, and the claims it makes (see `listings.md`) |
| `manifest.json` | Every Store screenshot in listing order: its raw source, theme, crop, en-US caption and alt text (LIST-8) |
| `capture/shots.ps1` | The capture script, run in the test VM once per listing locale |
| `capture/session-setup.sh`, `capture/capture-locale.sh` | The hooks windows-build-tools' `capture-locales.sh` runs: WSL 2, the distros and the app once per session, then `shots.ps1` per language |
| `capture/wsl-distros.ps1`, `capture/keep-ubuntu.ps1` | WSL, its 2 GB limit and the stock distros in the guest; Ubuntu kept running after each restart |
| `raw/microsoft/<locale>/` | The raw captures, one folder per listing locale: the test VM's whole desktop, each with the `.json` sidecar the capture helper writes |
| `microsoft/screenshots/<locale>/` | The listing screenshots, rendered from that locale's raw captures, with its generated first screenshot (`00-hero-dark.png`) |
| `microsoft/text-free/` | The hero without its text, for the website (`npm run hero` writes it) |

## Screenshots

They are real captures of the installed app on the Windows 11 test VM with stock Ubuntu and Debian distros (WSL 2, with WSL's VM limited to 2 GB and 2 processors by `.wslconfig`, so the flyout's VM CPU and memory cards show) installed under `C:\WSL`, so no personal distro names, user names or paths show. Every capture is dark, with window effects on and the dark wallpaper. The manifest names a capture per listing locale (below), each at 200% scale. A new or changed screenshot is approved by the maintainer before it is committed.

- **Render** with `npm run shots:render` (winui-app-kit's renderer; its README has the rules): each locale's captures in `raw/microsoft/<locale>/` are cropped to 1366 x 768 (a 200% capture in logical pixels, then halved) and written to `microsoft/screenshots/`. Recaptioning needs no recapture; a new look does.
- **Check** with `npm run check:screenshots` (part of `npm run validate`): every listing locale has its captures, each with its sidecar and following the capture rules above, every screenshot is the renderer's output, and the captions match the en-US `screenshotCaptions` in `listings.json`.
- **Sync** with the next Store release: the Store workflow's `screenshots` input uploads every locale's set, its hero first, with that locale's captions from `listings.json`.

A UI change that shows in a screenshot means recapturing that shot.

## Localized captures

Every screenshot is a capture per listing locale (en-US, es-ES, fr-FR, de-DE, zh-CN, pt-BR and ja-JP; en-CA and fr-CA reuse en-US's and fr-FR's through `copyFrom`), so Windows and the app show the listing's language, at 200% display scale (3840 x 2160 for the 1920 x 1080 desktop). The kit's renderer crops a 200% capture in logical pixels and halves it to 1366 x 768. Status: recaptured on the `win11` test VM at 200% in every listing locale with WSL 2, so the flyout shows its CPU and memory cards (December 11, 2026, from the v1.3.1 dev build; approved from en-US and de-DE). `npm run validate` fails when a listing locale's captures are missing (the Store workflow runs it before publishing). A new set goes to the maintainer for approval as the en-US and one other locale; the rest must pass the checks.

- **Sample data:** the distros are stock Ubuntu and Debian, whose names, versions (Ubuntu 26.04, Debian 13) and location (`C:\WSL\Ubuntu`) are product names and paths, the same in every language, so there is no per-locale fixture. The installed WSL's version details on the Overview page come from WSL itself.
- **What the app does not translate:** nothing in these screens; every catalog string has its translation in all six languages (a few, such as Details, Terminal and GB, are the same word in some languages).
- **The app's language** is set by the script in `settings.json` (`Language`), so it never depends on Windows' language list.
- **No translated text in the script:** `capture/shots.ps1` finds everything by automation ID (`FlyoutHeader`, `DistroPower_<distro>`, `DetailsButton`, `DistroNavItem_<distro>`) or the tray tooltip's app name, which is not translated.

All seven languages are captured in one throwaway session on the `win11` test VM by windows-build-tools' `vm/app-test/capture-locales.sh` (its README, "Localized captures"), with this repo's two hooks. It took 30 minutes for all seven on December 11, 2026, about 4 minutes a language. From the repo root, with the newest dev package built (`npm run package:desktop:dev`):

```bash
source /development/windows-build-tools/vm/app-test/app-test.sh && app_test_use win11
APP_TEST_LOCK_MINUTES=60 app_test_lock
/development/windows-build-tools/vm/app-test/capture-locales.sh \
    --setup store-assets/capture/session-setup.sh --capture store-assets/capture/capture-locale.sh \
    --date "$(TZ=America/Toronto date -d tomorrow +%F)" --out .artifacts/captures \
    en-US de-DE es-ES fr-FR zh-CN pt-BR ja-JP
app_test_unlock
```

1. **Session and languages:** the driver starts the session with a 3840 x 2160 display and a sound card, pins the clock and prepares the 200% screenshot desktop; per language it switches Windows' display language, restarts and checks the desktop shows it. The language packs are installed once on the base disk (`Install-Language <locale> -ExcludeFeatures`, then `guest-slim.ps1 -Step Clean`), which stays in en-US.
2. **Setup, once (`capture/session-setup.sh`):** enables `VirtualMachinePlatform` and `Microsoft-Windows-Subsystem-Linux` in one `dism` call and restarts, installs WSL from its GitHub MSI, then `capture/wsl-distros.ps1` writes `.wslconfig` (`[wsl2]`, `memory=2GB`, `processors=2`) before importing stock Debian and Ubuntu under `C:\WSL` with `--version 2` (Ubuntu the default, Debian stopped); the hook stops the run if the limit is not in place. Then the Windows App Runtime and the newest dev package. With a 1 GB limit the memory card read a full "1 GB of 1 GB", so the limit is 2 GB.
3. **Capture, per language (`capture/capture-locale.sh`):** starts Ubuntu again (a restart stops it, `capture/keep-ubuntu.ps1`), runs `capture/shots.ps1 -Locale <locale>` in the desktop session and copies each `.png` and `.json` back. Copy them into `raw/microsoft/<locale>/` under the manifest's names.
4. **Render and check** with `npm run shots:render`, `npm run hero` and `npm run validate`: the check fails for any listing locale without its capture, so a locale is done only when all of its captures are committed.

## The first screenshot: a generated hero

Store search shows only the first screenshot, at about 320 x 180, so it is a generated hero (D-123): a green panel with the icon, name, headline and subline, beside the real tray list from that locale's `raw/microsoft/<locale>/00-tray-dark.png`, enlarged whole. Each listing locale has its own, drawn from its own capture and its `heroHeadline` and `heroSubline` in `listings.json`; en-CA and fr-CA use en-US's and fr-FR's. Its caption is the subline. `npm run hero` draws them (devkit, through winui-app-kit's `scripts/devkit`), and `npm run check:hero` in `validate` fails when one no longer matches its inputs. New or changed headlines are approved by the maintainer, like any screenshot.
