# Changelog

All notable changes to Art14 Helper. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow
[Semantic Versioning](https://semver.org/).

## [Unreleased]

## [1.3.5] - 2026-12-27

### Removed
- Reading the Fn lock from the BIOS, added in 1.3.4. A proper test showed the BIOS only repeats
  what the app last set and misses the Fn key, so the setting still shows the last choice made
  in the app. Choosing in the app is always exact.

## [1.3.4] - 2026-12-27

### Fixed
- The app reads the Fn lock from the BIOS before showing it. (Correction: this turned out not
  to follow the Fn key, contrary to what this entry first said; the next version removes it.)
- Magnetic camera popups match what really happens. Attaching the camera on top of the screen
  now shows "Camera connected" with which way it faces (or the F8 privacy reminder), and
  putting it into its storage slot shows "Camera stored". Before, the slot events were read
  as attaching and removing, and attaching itself showed nothing.

### Added
- Keyboard light can turn off after 5 or 10 seconds idle too, as in HONOR's own settings.
- Phone transfer: photos and files between the laptop and any phone over your Wi-Fi, with
  no app or account on the phone. Scan the QR code, and the phone's browser shows one list
  of what went each way, with a button to send. Files from the phone go to
  `Downloads\From phone`; files dropped on the window are offered to the phone without
  being copied. It runs only while its window is open, under a new random link each time.
- A phone tapping the palm rest's NFC mark opens Phone transfer (read-only; the tag isn't
  changed).

### Changed
- The Display page says what the color modes change: vivid colors, while white and grays
  stay as they are with "Keep native white" on. It explains why a desktop of windows and
  text looks the same in every mode. The user guide has the same answer.

## [1.3.3] - 2026-12-15

### Added
- Copy diagnostics has a "Hardware details" section: graphics chip, built-in screen model,
  where the color data comes from, and the touch and vendor input devices by model ID. It
  shows what another HONOR model would need to get the touchpad, touchscreen and color
  features, and whether the light sensor and HONOR's camera driver are there. Model IDs
  only, never serial numbers.

### Changed
- Careful on HONOR laptops other than the MagicBook Art 14: the charge limit and keyboard
  light appear only once that laptop's BIOS confirms them, and the first start changes
  nothing there (no charge limit, keyboard mode, Fn mode or color mode) until you choose it.
  The Art 14 works exactly as before.

### Fixed
- The Sound page says "Sound effects driver missing" when Windows installed HONOR's audio
  without its effects engines (common after a clean install), instead of a spatial/stereo
  switch that changes nothing. On the Art 14 the Drivers page installs them under "Missing
  from this Windows": the exact packages checked for this laptop, downloaded from
  Microsoft's server and checked by SHA-256 and Microsoft's signature. The user guide
  explains doing it by hand.
- F8 no longer says "Camera off" on a laptop without HONOR's camera driver, where nothing
  turns the picture black; it says the switch needs that driver.
- On a 60 Hz screen the Display menu shows the one rate instead of "60 Hz" twice, and the
  fastest rate is the fastest of the current resolution, so choosing it always works.
- Error messages from Windows tools (driver backup, touchscreen, sign-in task) are readable
  on Russian and other non-English Windows instead of garbled.
- Knuckle screenshots go to Windows' Screenshots folder wherever it is (moved, or in
  OneDrive), the same place as Win+PrtScn, and the popup names that folder.
- The touchscreen switch is found on Windows in any language and with any touchscreen maker.
  The app looked for the English device name (or the Art 14's own touchscreen); it now
  recognises the standard touchscreen hardware ID, which is the same everywhere and stays
  while the touchscreen is off.
- The Sound page (spatial or stereo) is back on laptops where HONOR PC Manager never ran,
  for example after a fresh Windows install. The app looked for the settings PC Manager
  creates; it now recognises HONOR's audio drivers themselves and creates the settings the
  first time.
- Setup no longer says "Setup failed" after a successful install. On some systems Windows
  refused to start the freshly installed app from the download folder; setup now starts it
  from its program folder, falls back to the sign-in task, and if neither works tells you
  the install is done and to start the app from the Start menu.

## [1.3.2] - 2026-11-29

### Fixed
- Touchpad edge gestures (brightness, volume) and the knuckle screenshot work again after a
  long sleep. The touchpad's reader ended when Windows powered the touchpad down, and only a
  "device reconnected" notice started it again, which Windows doesn't always send. The app
  now checks the reader after every wake and looks for the touchpad itself for 30 s after
  it disappears.

## [1.3.1] - 2026-11-27

### Fixed
- Keyboard light Auto follows the room again while you work. It used to change only at
  start, after wake or when the mode was picked: with the change sensitivity the app asked
  for, this laptop's light sensor driver sends no reports at all. Auto now checks the sensor
  every 2 seconds, only while it's on and the screen is on.
- Auto is now plainly on in the dark and off in bright light: in Auto the firmware has no
  dim step (any level other than 0 is full brightness), so the in-between levels did nothing.

## [1.3.0] - 2026-11-27

### Added
- Russian and Simplified Chinese. The app follows Windows' display language, or the language
  chosen in Settings > System > Language; the choice applies at once. The log and Copy
  diagnostics stay in English for bug reports.

### Changed
- Chinese text uses Windows' Chinese interface font (Microsoft YaHei UI), so a line never
  mixes fonts.
- Popups are wider when needed, and the title keeps its room before the detail is cut.

### Fixed
- The switch's On/Off label is as wide as the word needs.
- The tray tooltip leaves out whole lines when it's full, instead of cutting one mid-number.
- Error messages stay in English in the log and Copy diagnostics, and show translated in
  dialogs, BIOS errors included.
- Restoring a settings backup shows its language at once; the Drivers page status follows a
  language change; a copy started through UAC speaks the same language as the app.
- The home page's refresh-rate tip shows only at the panel's highest rate.
- Many Russian and Chinese wordings polished after a native-speaker style review.

## [1.2.0] - 2026-11-27

### Added
- ACCESSIBILITY.md: what works with the keyboard, screen readers and other assistive
  technology, the known gaps with workarounds, and how to report a barrier.
- The log says why the app closed (tray menu, installer, Windows shutting down, a copy with
  admin rights taking over), and at the next start when a run ended without closing (Task
  Manager, a crash, power loss).
- Limited mode is no longer silent: without admin rights, a popup and the tooltip say so,
  and **Restart with admin rights** at the top of the tray menu fixes it.
- Leftovers in the working folder (for example a driver download cut short) are removed
  after a day.
- **Tell me about new versions** (Settings > System, off by default): once a week the app
  asks GitHub for its latest release, sending only its version, and when a newer one is out
  says so once and adds an entry to the tray menu that opens the release page. It never
  downloads anything.
- Silent install and uninstall for scripts and package managers: `--install --silent` and
  `--uninstall --silent`, with no window and an exit code that says how it went. Windows'
  app list gets a matching quiet uninstall command.

### Fixed
- Popups follow Windows' Animation effects switch: with it off, they appear and go without
  sliding or fading.
- A copy started with admin rights now takes over from one running without them, instead of
  opening its window and closing, which left the BIOS features off until the next sign-in.
- If the BIOS interface isn't ready (right after boot or wake), the app looks again a minute
  later instead of giving up until it restarts.
- The log can no longer flood the disk: at most 120 lines a minute and 4000 characters a line,
  on top of the existing 2 MB cap.

## [1.1.0] - 2026-11-27

### Added
- Popup when the magnetic camera is taken off or put back; put back while the F8 privacy
  switch is on, it says so, instead of apps silently getting a black picture.

### Changed
- Popups rise gently into place as they fade in, like Windows' own flyouts.

## [1.0.1] - 2026-11-26

### Fixed
- Started without admin rights (e.g. reopened from the Start menu after the app closed), the
  app now hands over to its elevated sign-in task again instead of running without fans,
  temperatures, the brightness flyout and other BIOS features. Administrators filtered by
  UAC were taken for standard users.

## [1.0.0] - 2026-11-24

The first release.

### Battery
- Charge limit: Home 40–70 %, Office 70–90 %, Travel 95–100 %, or off; put back after
  wake when the firmware drops it.
- Charge to 100 % once, until the next unplug.
- Battery health against the design capacity with cycle count, and Windows' battery report.

### Keyboard and keys
- Keyboard light Off, Dim, Bright and Auto (from the light sensor, with hysteresis, dwell
  time and a fade), idle timeout.
- Fn lock: standard F-keys or media keys.
- F7 microphone mute for every app with the key's LED, F8 camera privacy switch, F12
  screen snip, F10 and F11 open a chosen app.

### Touchpad
- Vibration and press sensitivity; left-edge brightness and right-edge volume gestures.
- Knuckle double-tap screenshot, saved and copied to the clipboard.

### Display
- Refresh rate 120 Hz, 60 Hz or Auto by power source.
- Calibrated sRGB, Display P3 and Adobe RGB color modes from the panel's factory
  measurement, loaded into the Intel graphics driver, with matching color profiles.
- Touchscreen on or off.

### Power
- Windows power mode in one click.
- Keep awake for a set time or until turned off, optionally keeping the screen on and
  apps from showing you as away; it carries on after an app update or restart.
- Remote mode: awake, screen off and running with the lid closed; separate lid switches.

### App
- Windows 11-style settings window, light and dark, with keyboard navigation; the same
  choices in the tray menu.
- Windows 11-style popups, only for keys, automatic changes, failures and unseen results.
- BIOS and driver updates from HONOR's catalog with checked downloads; driver backup and
  restore.
- Settings backup and restore; Copy diagnostics for bug reports.
- Installer, updater and uninstaller; starts at sign-in without prompts.
- One native exe of about 10 MB, about 11 MB of memory, no work while idle.

[1.3.5]: ../../releases/tag/v1.3.5
[1.3.4]: ../../releases/tag/v1.3.4
[1.3.3]: ../../releases/tag/v1.3.3
[1.3.2]: ../../releases/tag/v1.3.2
[1.3.1]: ../../releases/tag/v1.3.1
[1.3.0]: ../../releases/tag/v1.3.0
[1.2.0]: ../../releases/tag/v1.2.0
[1.1.0]: ../../releases/tag/v1.1.0
[1.0.1]: ../../releases/tag/v1.0.1
[1.0.0]: ../../releases/tag/v1.0.0
