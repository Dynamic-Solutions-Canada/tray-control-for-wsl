<p align="center">
  <img src="assets/generated/icon-256.png" alt="Tray Control for WSL" width="120">
</p>

<h1 align="center">Tray Control for WSL</h1>

<p align="center">
  See at a glance which of your WSL distros are running, and start or stop them from the Windows tray.
</p>

<p align="center">
  <a href="https://apps.microsoft.com/detail/9MTQWTX87B8J"><img src="https://get.microsoft.com/images/en-us%20dark.svg" alt="Get Tray Control for WSL from the Microsoft Store" height="56" align="middle"></a>
</p>

<p align="center">
  <img src="store-assets/microsoft/screenshots/en-US/00-hero-dark.png" alt="Tray Control for WSL's name and the headline &quot;Start and stop WSL distros from the tray.&quot; on a green panel, beside the app's real tray popup, enlarged: cards for the WSL virtual machine's CPU and memory, Debian stopped with a Start button, Ubuntu running with a Stop button, and 1 of 2 running." width="760">
</p>

<p align="center">
  <img src="store-assets/microsoft/screenshots/en-US/03-overview-dark.png" alt="The Overview page: your distros, WSL's idle timeout and Shut down WSL" width="250">
  &nbsp;
  <img src="store-assets/microsoft/screenshots/en-US/04-distro-dark.png" alt="A distro's page: WSL version, location, init system and shortcuts" width="250">
</p>

WSL distros keep running in the background, using memory, long after the terminal that started them is closed, and Windows gives no sign of which ones are up. Tray Control for WSL puts that answer in the tray for developers and anyone else who uses WSL: one look shows what is running, and one click starts or stops a distro, without typing `wsl` commands.

## Features

- **Status in the tray:** a green dot means at least one distro is running, amber means one is starting or stopping, and no dot means nothing is running. Hover for a summary.
- **Start and stop with a click:** click the tray icon for a list of your distros with a Start or Stop button and shortcuts to a terminal and its files for each, and a Details button for the full window.
- **CPU and memory at a glance:** above the list, two cards show how much CPU WSL is using (with the last minute as a small graph) and how much memory, against the limits WSL runs with. They are measured from Windows, only while the list is open (or Home Assistant is connected), so they never keep a distro running.
- **Safe stops:** stopping asks for a second click. Distros that use systemd (Ubuntu's default) shut down cleanly, so services stop in order and programs get a chance to exit. If one hasn't stopped after 2 minutes, you can force it.
- **Shut down WSL:** stop every distro at once, then free WSL's memory, from the tray or the Overview page.
- **Home Assistant:** turn it on in Settings and the PC shows up in Home Assistant as an ESPHome device, with a switch to start or stop each distro, WSL's CPU and memory, and Shut down WSL, for dashboards, automations and voice assistants. No add-on or MQTT broker needed. See [Home Assistant](docs/home-assistant.md).
- **Details for each distro:** its WSL version, location and, for WSL 2, disk size, with shortcuts to a terminal or its files.
- **Fits in:** follows Windows' light or dark theme and language, and can start when you sign in.

## Get it

Get Tray Control for WSL from the **[Microsoft Store](https://apps.microsoft.com/detail/9MTQWTX87B8J)**. It installs and stays up to date automatically. To build it yourself instead, follow the [development guide](docs/development.md).

Tray Control for WSL collects no telemetry or crash reports. Home Assistant control, when you turn it on, stays on your local network.

### Requirements

- Windows 11 on x64 or ARM64.
- WSL with at least one installed distro.

## How it works

Tray Control for WSL reads your distros from Windows and checks which ones are running every few seconds. To keep a started distro running with nothing open in it, the Overview page shows WSL's idle timeout and how to change it (`instanceIdleTimeout=-1` in `.wslconfig`).

Docker Desktop's own distros are hidden unless you turn them on in Settings.

## Languages

Tray Control for WSL is available in English (United States and Canada), Spanish, French (France and Canada), German, Simplified Chinese, Brazilian Portuguese and Japanese. It follows Windows' language unless you pick one in Settings.

## Developers

- [Development guide](docs/development.md): build, install, checks, and where the app stores data.
- [Home Assistant](docs/home-assistant.md): setting it up, the entities, and a dashboard card.
- [Agent instructions](AGENTS.md): architecture, behavior rules and conventions.

## License

Copyright (c) 2026 Dynamic Solutions. Licensed under the [PolyForm Noncommercial License 1.0.0](LICENSE), free for personal and other noncommercial use.
