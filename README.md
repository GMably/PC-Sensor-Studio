# PC Sensor Studio

A Windows app that shows your PC's sensors right on the desktop, in widgets you build yourself: temperatures, usage,
clock speeds, power draw, memory, network, time and volume.
The app reads the sensors itself: no other program and no administrator rights. One switch adds processor temperature, motherboard
and fans through a small driver, and another adds the sensors of HWiNFO if you use it.

![Animated overview: the sensors you pick land on the desktop, a widget is built with the mouse, the themes change](docs/images/presentation.webp)

## What the app can do

### Widgets for every use

![Panoramic bar, detail card, graphs, gauge, text values, processor and graphics card panels, date and volume](docs/images/widgets.png)

- **Panoramic bar**: the time and the key readings side by side.
- **Gauge**, **text values**, **graphs** and **detail card** (minimum, average, maximum).
- **Panel**: several sensors, texts, the time and graphs, placed wherever you like in a single frame.
- **Background**: a frame you stretch behind several panels to bring them together.
- **Volume**: the Windows volume, adjusted with the mouse wheel or a click, with a mute icon on hover.
- **Taskbar**: a few values inside the Windows taskbar, next to the clock or anywhere along it, on the monitor of your
  choice or on all of them.
- **Custom**: a value, a bar or a graph for each sensor.

Every widget can be moved and resized with the mouse, locked, kept on the desktop or above other windows, and set to let
clicks through. The **Layout** page shows a map of your screens, where you move widgets one by one or as a whole block.

### An editor you use with the mouse

![Panel editor: elements, position and layout](docs/images/editeur.png)

- Panel elements are placed with the mouse, snap to each other and can be nudged pixel by pixel with the keyboard.
- Graphs cover from 1 minute to 1 hour, smoothed or not, with an adjustable gradient and scale.
- "Simulate sensors" animates the widgets with made-up values, so you can set them up without launching a game.

### Your PC's sensors

![Sensor list, sorted by component](docs/images/capteurs.png)

- Search and filter by component, with current, minimum, maximum and average values.
- Add a sensor to a widget straight from the list.
- Refresh every 0.5, 1, 2 or 5 seconds.
- If the sensors can no longer be read, the affected widgets say so, then the app tries again on its own.

### A look of your own

![Appearance page: dark and light themes, custom themes and fonts](docs/images/apparence.png)

- Dark and light themes, plus your own themes built from six colors.
- Fonts installed on the PC or added from a file.
- For each widget: theme, colors, font, transparency and corner rounding.

### Profiles to switch desktops

![Profiles page: saved profiles and ready-made profiles](docs/images/profils.png)

- A profile keeps all your widgets, with their position, size and look, and the theme if you want.
- Five ready-made profiles: Minimalist, Full monitoring, Gaming, Desktop and Temperatures.
- Export to and import from a file.

### In your language

- English, French, German, Spanish, Italian, Portuguese (Brazil), Russian, Simplified Chinese and Japanese.
- The app follows the Windows language, or the one you pick in Settings: the window and the widgets change right away.

### Stays out of the way

- Starts with Windows, without a window: only the widgets and an icon near the clock appear.
- A few percent of one CPU core (see "Resource usage").
- Handles multiple monitors, even when they are unplugged and plugged back in.

*The values in these images are examples, and some come from an earlier version that relied on HWiNFO (FPS, processor
temperature).*

## Requirements

- Windows 11 x64
- .NET 10 SDK (version pinned in `global.json`)

### What the app can read

Most sensors are read by [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) (MPL-2.0), an
open-source library included in the app: there is nothing to install. Windows itself provides the rest.

| Component | Readings |
|---|---|
| Processor | Usage and clock speed (total and per thread), effective clock, power (total and per core) |
| Graphics card | Everything its driver provides: temperatures, usage, clocks, power, video memory, fans |
| Memory | Load, used and available, physical and virtual; page file |
| Drives | Temperature, activity, read and write speeds, totals; for NVMe SSDs: remaining life, spare, warning, lifetime reads and writes |
| Network | Download and upload speeds, totals |
| Battery | Charge, voltage, power |

Windows gives the readings below only to a driver, so they are off by default and left out, never estimated.

**Settings › Sensor reading › Read the processor, motherboard and fans** adds them, without HWiNFO:

| Component | Readings |
|---|---|
| Processor | Temperature (total and per chiplet), voltages when they are reliable |
| Motherboard | Temperatures, voltages, speed and command of each connected fan |
| Memory | Temperature of each module that has a sensor |

- The app downloads [PawnIO](https://pawnio.eu), an open-source driver signed by Microsoft, from its official GitHub page, checks
  the file, and installs it with your permission. Nothing is downloaded if it is already installed.
- PawnIO only answers administrators. The app keeps running without those rights: a small Windows service reads the sensors for it.
  The service takes no orders, starts when the app needs it, and stops about a minute after the app closes.
- Some game anti-cheat systems may reject drivers of this kind. **Remove the service** in the same place undoes the installation;
  PawnIO itself is removed from **Settings › Apps › Installed apps** in Windows, since other programs may use it.
- What is read depends on the motherboard and the processor. Fans are only read, never controlled.

**Never read by the app itself:** FPS, memory timings and the temperature of each core.

**Settings › Sensor reading › Add HWiNFO sensors** brings those in (off by default). [HWiNFO64](https://www.hwinfo.com) is a
separate program: it must be open, with its "Shared Memory Support" option enabled. In the free version of HWiNFO, this option
turns itself off after 12 hours and has to be re-enabled by hand. If HWiNFO stops, the app keeps its own sensors and the others
show "—".

Widgets created with version 1.2.0 and earlier, which used HWiNFO, are all kept. With the switch on, they work as before. With it
off, they find their sensors again when the match is certain; otherwise the value shows "—" and you can pick another sensor in
the editor.

## Install

1. Download **`PC-Sensor-Studio-Setup-….exe`** from the
   [Releases](https://github.com/GMably/PC-Sensor-Studio/releases/latest) page, then open it.
2. If Windows shows "Windows protected your PC", click **More info**, then **Run anyway**: the installer does not have a
   paid signature, so Windows does not know who made it.
3. Follow the wizard. No administrator rights are needed, and .NET is included.

You need Windows 11 (64-bit), nothing else. HWiNFO64 is optional (see "What the app can read").

- Updating: **Settings › Update** inside the app (version 1.2.0 and later) downloads the latest release from GitHub, checks it,
  installs it and reopens the app. The app only contacts GitHub when you click there. You can also open the new installer;
  it replaces the installed version (and closes it if it is running).
- Installing never touches your settings, widgets and profiles (`%APPDATA%\PC Sensor Studio`).
- Uninstalling: **Settings › Apps › Installed apps**. You are asked whether to delete the settings as well. If you installed the
  sensor service, Windows asks for permission to remove it too.
- If launch at Windows startup is enabled, it points to the installed version.

## Build and test

```powershell
dotnet build PcSensorStudio.slnx
dotnet test PcSensorStudio.slnx
dotnet run --project src/PcSensorStudio.App
```

To install straight from the source code, without the installer: `Installer PC Sensor Studio.cmd`
(the .NET 10 SDK is required).

### Publish a new version

1. Change `<Version>` in `Directory.Build.props` and describe what's new in `installer/NOTES.md`.
2. Push the matching tag, for example `v1.1.0`.

GitHub then runs the tests, builds the installer, tries it on a fresh Windows (install, update, uninstall), then
publishes it under "Releases" (`.github/workflows/release.yml`).

## Structure

| Project | Role |
|---|---|
| `src/PcSensorStudio.Core` | Sensor models, registry, history, widget and profile models. No dependency on WPF. |
| `src/PcSensorStudio.Hardware` | Reads the sensors: LibreHardwareMonitor (usage, graphics card, memory, network, battery), Windows counters (processor power and clocks, page file) and Windows storage queries (drive temperature, health and activity). `Driver` folder: what only a driver can read, and the link between the app and the service. |
| `src/PcSensorStudio.SensorService` | Optional Windows service that reads the sensors with PawnIO. Installs and removes itself. |
| `src/PcSensorStudio.HWiNFO` | Optional source: reads HWiNFO shared memory v2, connection states, reconnection. |
| `src/PcSensorStudio.Storage` | Settings and profiles as JSON, import and export. |
| `src/PcSensorStudio.App` | WPF application: main window, widgets, editor, themes, Windows integration. |
| `tests/*` | xUnit tests. The HWiNFO tests rely on a real capture of the shared memory. |
| `tools/PcSensorStudio.Diagnostic` | Lists every sensor read by `PcSensorStudio.Hardware`. |
| `installer/*` | Installer (Inno Setup), how it is built and its automated trial run. |
| `tools/Install-PcSensorStudio.ps1`, `tools/Uninstall-PcSensorStudio.ps1` | Install and uninstall from the source code. |
| `tools/New-AppIcon.ps1` | Generates the app icon (`Assets/AppIcon.ico`); run it with PowerShell 7 (`pwsh`). |

NuGet package versions are centralized in `Directory.Packages.props`, and shared build settings in
`Directory.Build.props`.

## Application files

- Settings: `%APPDATA%\PC Sensor Studio\settings.json`
- Widgets: `%APPDATA%\PC Sensor Studio\widgets.json` (position in screen pixels, size, displayed sensors, look)
- Custom themes: in `settings.json` (six `#RRGGBB` colors per theme, the others are derived from them); a profile saved
  with the app theme also contains its custom theme
- Fonts added from a file: `%APPDATA%\PC Sensor Studio\fonts` (one subfolder per font, not installed in Windows).
  An exported profile does not contain the fonts.
- Profiles: one JSON file per profile in `%APPDATA%\PC Sensor Studio\profiles`
  (`pc-sensor-studio-profile` format, schema version 1; exported files use the same format)
- Graph history: in memory only (at most 3,600 readings per displayed sensor, which is one hour at the default rate).
  Graphs fill up from the moment the app starts.
- Start with Windows: "PC Sensor Studio" value in `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, launched with
  `--background` (no window, only the widgets and the icon near the clock)
- Log: `%LOCALAPPDATA%\PC Sensor Studio\logs\app.log`
- Sensor service, only if you installed it: `C:\Program Files\PC Sensor Studio\Sensors` (Windows service `PcSensorStudioSensors`)

## Multiple monitors

Widget positions are saved in screen pixels, including on a monitor placed to the left of the main one (negative
coordinates). If a monitor is unplugged, its widgets temporarily appear on the main monitor without losing their saved
place, then go back as soon as the monitor is plugged in again. A temporary widget that you move by hand takes its new
place.

## Resource usage

The figures below were measured up to version 1.2.0, when HWiNFO did the reading in its own process. The app now reads the sensors
itself, which costs more: ≈ 4.6% of one core and 97 MB of private memory, measured over 25 seconds with three widgets (Debug
build, Ryzen 5 5600 and GeForce RTX 4070, reading every second, while other programs kept the processor busy). Most of it goes
to the graphics card; a slower refresh in Settings lowers it.

Measured in a Release build (`dotnet build -c Release`) on a Ryzen 7 7800X3D, with HWiNFO refreshing every second,
three widgets (panoramic bar, gauge, text) and the main window closed:

| | Before optimization | After |
|---|---|---|
| CPU (average over 8 to 12 minutes) | ≈ 0.9% of one core | ≈ 0.35% of one core |
| GPU | 0.04% | 0% |
| Private memory | 122 → 145 MB (sawtooth) | 99 to 109 MB, stable |
| Private memory after closing the main window | 176 MB | 118 MB |

With five panels (31 elements, including five one-hour graphs already full), the date, a background and the volume, main
window closed, over 8 minutes: ≈ 0.36% of one core and 117 to 126 MB of private memory, stable (version 1.0.0). Since
version 1.0.1, graphs are redrawn at every reading: ≈ 0.6% of one core, measured over 50 seconds with 30-minute graphs.

- Widgets are drawn by the CPU: for a small transparent window, this costs less than drawing on the GPU and then copying
  every frame back.
- Only visible widgets are updated, and only the texts that changed; graphs move forward at every reading.
- When only the widgets are running, the app cleans up its memory once a minute (about 10 ms), and gives the main
  window's memory back to Windows when it is closed.
