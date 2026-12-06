# Home Assistant

Tray Control for WSL can show up in Home Assistant as an ESPHome device, so you can start and stop WSL distros from a dashboard, an automation or a voice assistant, and see how much CPU and memory WSL is using. It needs no MQTT broker and no ESPHome add-on: Home Assistant's built-in ESPHome integration finds the PC by itself.

## Set it up

1. In Tray Control for WSL, open Settings and turn on **Let Home Assistant start and stop distros**.
2. Make sure Windows treats your network as **Private** (Settings, Network & internet, your Wi-Fi or Ethernet connection, Network profile type). On a Public network Home Assistant can't connect, and the app's Settings page says so.
3. In Home Assistant, open Settings, Devices & services. Tray Control for WSL appears as a discovered ESPHome device named after your PC. Select **Add**.
4. When Home Assistant asks for the encryption key, use **Copy key** in the app's Settings and paste it.

If Home Assistant doesn't discover the PC (for example, it is on another network segment), add the ESPHome integration by hand with the PC's address and the port the Settings page shows ("Listening on port 6721", or another port when that one is taken).

## What Home Assistant sees

| Entity | What it does |
| --- | --- |
| One switch per distro, named after it | On while the distro runs. Turning it on starts the distro, like Start in the tray. Turning it off stops it, like Stop: cleanly for distros that run systemd, at once for others. Home Assistant never force-stops a distro: if one hasn't stopped after 2 minutes, its switch turns back on and the app offers Force stop. |
| WSL running (binary sensor) | On while the WSL 2 virtual machine is running. |
| VM CPU (sensor) | How busy the processors WSL may use are, in percent, averaged over about 10 seconds. |
| VM memory (sensor) | Memory the WSL 2 virtual machine is using, in MiB. |
| Shut down WSL (button) | Stops every running distro, then shuts down WSL to free its memory, like the button in the app. It never forces a distro: if one doesn't stop in time, it stays running, WSL is not shut down, and the Overview page says which distro is still running. |

The switches follow the app's list: Docker Desktop's own distros appear only while **Show Docker Desktop's internal distros** is on. Installing, removing or renaming a distro reaches Home Assistant within a few seconds, and Home Assistant reconnects to read the new list. Home Assistant knows a switch by its name, so renaming a distro replaces its switch with a new one: update any card or automation that used the old one.

Whether a started distro keeps running is up to WSL's idle timeout, as it is from the tray. The app's Overview page shows the current setting.

CPU and memory are read from Windows, never from inside WSL, so reading them can't keep a distro running. They are read only while Home Assistant is connected.

Home Assistant builds the entity ids from the device's name and area, for example `switch.office_tray_control_for_wsl_ubuntu` for a distro named Ubuntu on a PC in the Office area. Find yours on the device page, and use it in place of that id in the example below.

**New key**, in the app's Settings, makes Home Assistant ask for the key again and keeps the same device and entities. Reset settings turns the setting off but keeps the key.

## A card for your dashboard

This tile shows whether a distro is running; tap it to start or stop it. Add it with a dashboard's **Add card**, **Manual**, and paste:

```yaml
type: tile
entity: switch.office_tray_control_for_wsl_ubuntu
name: Ubuntu
icon: mdi:penguin
features_position: inline
features:
  - type: toggle
```

## Privacy

Everything stays on your local network: the app announces the PC there and accepts connections on its port, encrypted with your key, and sends nothing to the internet. Turning the setting off stops both. The [privacy policy](https://www.dynamic-solutions.ca/privacy/tray-control-for-wsl) has the details.
