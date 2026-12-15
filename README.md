<div align="center">

<img src="docs/images/icon.png" width="96" alt="Art14 Helper icon">

# Art14 Helper

**A small, fast replacement for HONOR PC Manager on the HONOR MagicBook Art 14.**<br>
One 10 MB exe in English, Russian and Chinese. No services, no telemetry, no ads, no CPU while idle.

[![License: GPL v3](https://img.shields.io/badge/license-GPL%20v3-0b7a6b?style=flat-square)](LICENSE)
![Windows 11](https://img.shields.io/badge/Windows-11-0078d4?style=flat-square)
![.NET 10 NativeAOT](https://img.shields.io/badge/.NET%2010-NativeAOT-512bd4?style=flat-square)

**[Download the latest release](../../releases/latest)**

<img src="docs/images/app.png" width="820" alt="The Art14 Helper settings window">

</div>

> [!NOTE]
> Unofficial. Not made, endorsed or supported by HONOR. HONOR and MagicBook are trademarks
> of their owner, used here only to say which laptop this works with. Use at your own risk.

## At a glance

- **Tiny and quiet:** one native exe, about 11 MB of memory, no CPU at rest, no services.
- **Private:** no telemetry or accounts. The only network use is the driver check and an
  update notice you can turn on.
- **Speaks your language:** English, Russian and Simplified Chinese, following Windows.
- **Looks after itself:** it notices when it runs without admin rights and fixes that in one
  click, retries the BIOS after boot or wake, and logs why it ever closed.
- **Accessible:** full keyboard control, a tray menu screen readers can read, and popups that
  follow Windows' animation setting. See [Accessibility](ACCESSIBILITY.md).
- **Tested:** about 320 unit tests, and a self-test of the built exe on every change.

## Why

HONOR PC Manager wraps a handful of useful switches in a suite of apps, background services
and ads. Art14 Helper keeps the switches and drops the rest. It talks to the laptop's BIOS,
touchpad and graphics driver directly, waits for Windows to report changes instead of
polling, and runs in Windows 11's efficiency mode while no window is open: about 11 MB of
memory and no CPU at rest.

## Features

**Battery**
- Charge limit: Home 40–70 %, Office 70–90 %, Travel 95–100 %, or off.
- Charge to 100 % once, for a trip: the limit comes back by itself when you unplug.
- Battery health against the design capacity, cycle count, and Windows' battery report.

**Keyboard and keys**
- Backlight Off, Dim, Bright or Auto (on in the dark, off in bright light, from the light sensor), plus
  the idle timeout.
- Fn lock: standard F-keys or media keys.
- F7 mutes the microphone for every app and lights its LED; F8 is a camera privacy switch
  that works even during a call; F10 and F11 open an app of your choice.
- A popup when the magnetic camera is connected (and which way it faces) or stored, with
  a reminder when F8
  privacy is still on.

**Touchpad**
- Vibration strength and press sensitivity.
- Slide along the left edge for brightness, the right edge for volume.
- Knock twice with a knuckle for a screenshot, saved and copied to the clipboard.

**Display**
- Refresh rate 120 Hz, 60 Hz, or Auto: fastest on the charger, 60 Hz on battery.
- Calibrated sRGB, Display P3 and Adobe RGB, built from the panel's own factory measurement
  and loaded into the Intel graphics driver, with matching color profiles.

**Power**
- Windows' power mode one click away.
- Keep awake for 30 minutes to 4 hours or until turned off, optionally keeping the screen
  on and apps from showing you as away. It survives restarts and ends on time after sleep.
- Remote mode for work that runs while you're away: awake, screen off, and running with
  the lid closed.

**Maintenance**
- BIOS and driver updates from HONOR's catalog, with every download checked.
- Drivers a clean Windows misses (HONOR's sound effects, needed for spatial sound) installed
  in one click from Microsoft's own catalog.
- Driver backup and restore for a clean Windows reinstall, settings backup, and one-click
  diagnostics for bug reports.
- An optional weekly notice when a new version is out (off by default; it never downloads
  anything).
- Silent install and uninstall for scripts and package managers.

**Phone transfer**
- Photos and files between the laptop and any phone (Android or iPhone) over your Wi-Fi:
  scan a QR code, no app or account on the phone. Tap the phone on the palm rest's NFC
  mark to open it.

**Languages**
- English, Russian and Simplified Chinese, following Windows' display language or your choice
  in Settings > System.

## Popups

<div align="center">
<img src="docs/images/popups.png" width="760" alt="Popups in dark and light mode">
</div>

Popups look and move like Windows 11's own volume flyout. They appear only when you need
them: for a key or gesture (F7, F8, Fn+Space, the touchpad key, the knuckle screenshot),
for something that changed by itself (the charger plugged in, the camera connected or stored, Auto switching the refresh
rate, keep awake running out), or when a choice couldn't be applied. A choice you just made
in the menu or the settings window shows no popup: you can already see it. With Windows'
animation effects turned off, popups appear without motion.

## Install

Requires the HONOR MagicBook Art 14 (2024) with Intel Core Ultra and Windows 11.

1. [Download](../../releases/latest) `Art14Helper.exe` and run it. (winget: submitted as
   `HrachGevorgyan.Art14Helper`, waiting for Microsoft's review.)
2. Keep **Start with Windows** and **Apply recommended settings** on, click **Install** and
   accept the UAC prompt.

It installs to `C:\Program Files\Art14Helper`, where only administrators can write, and
starts at sign-in without prompts. To update, run a newer exe and click **Update**; your
settings stay. To uninstall, use Settings > Apps: it also puts the display colors and lid
settings back. What the recommended settings are is in the [user guide](docs/GUIDE.md).

For scripts and package managers, both work without a window (one UAC prompt, or none from
an elevated prompt), with exit code 0 on success:

```powershell
.\Art14Helper.exe --install --silent
& "C:\Program Files\Art14Helper\Art14Helper.exe" --uninstall --silent
```

A silent install uses the setup's defaults (Start with Windows, recommended settings; an
update keeps every choice). A silent uninstall removes the settings and leaves the charge
limit as it is.

**The exe isn't code-signed, on purpose.** Windows will call it an "unknown publisher".
Certificates cost money every year, and this free, open-source project will never pay for
one; a signature only says who built a file, not what it does. If you'd rather not trust a
download, read the code and [build it yourself](#build).

## Privacy

- No telemetry, no accounts, no ads, no self-updater.
- The Drivers page asks HONOR's update server for new versions: laptop model, BIOS and
  driver versions, Windows version and language. Never a serial number or anything personal.
- Only if you turn on **Tell me about new versions** (off by default), the app asks GitHub
  once a week for its latest release, sending nothing but its own version. It only tells
  you; it never downloads anything.
- Installing a driver Windows Update left out (Drivers page) downloads it from Microsoft's
  own download server; nothing is sent with it.
- Phone transfer answers only on your local network, only while its window is open, and
  only to the one-time link in its QR code; files never go through the internet.
- Nothing else goes over the network.
- Downloads are checked by HTTPS, SHA-256 and the digital signature of every program file.
- The app ships no HONOR files.

## Build

Needs Windows and the .NET 10 SDK. The Visual Studio C++ build tools ("Desktop development
with C++") give the native exe; without them you get a trimmed single file that works the
same.

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1 -SelfTest
dotnet test --project tests\Art14Helper.Tests\Art14Helper.Tests.csproj
```

The exe lands in `dist\`. `-SelfTest` runs its built-in check (WMI, devices, drawing, a
window opened and closed) without touching any setting.

## Documentation

| | |
|---|---|
| [User guide](docs/GUIDE.md) | Popups, setup, recommended settings, privacy details, FAQ |
| [Architecture](docs/ARCHITECTURE.md) | How the code is organized: threads, UI, startup |
| [Hardware reference](docs/HARDWARE.md) | Every BIOS command, event and register the app uses |
| [Hardware test](docs/HARDWARE_TEST.md) | The checklist for testing on the laptop |
| [Changelog](CHANGELOG.md) | What changed in each version |
| [Accessibility](ACCESSIBILITY.md) | Keyboard, screen readers, motion: what works, known gaps, workarounds |
| [Contributing](CONTRIBUTING.md) · [Security](SECURITY.md) · [Support](SUPPORT.md) | Helping, reporting, getting help |

## License

Copyright © 2026 The Art14 Helper authors. Free software under the
[GNU General Public License v3](LICENSE): use, study, change and share it; any version you
share stays free, with its source. No warranty.
