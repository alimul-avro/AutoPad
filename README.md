<p align="center">
  <img src="https://raw.githubusercontent.com/alimul-avro/AutoPad/main/docs/images/autopad-logo.png" width="112" alt="AutoPad Studio logo">
</p>

<h1 align="center">AutoPad Studio</h1>

<p align="center">
  <strong>Make any gamepad act like an Xbox 360 controller.</strong><br>
  Universal Windows controller driver, remapper, haptics and profile hub — built for <strong>generic, unbranded and hard-to-find-driver USB / HID gamepads</strong>.
</p>

<p align="center">
  <a href="https://github.com/alimul-avro/AutoPad/releases/latest"><img src="https://img.shields.io/github/v/release/alimul-avro/AutoPad?style=flat-square&label=latest%20release&color=6366F1" alt="Latest release"></a>
  <img src="https://img.shields.io/badge/Windows-10%20%7C%2011%20x64-0078D4?style=flat-square&logo=windows11&logoColor=white" alt="Windows 10 and 11 x64">
  <img src="https://img.shields.io/badge/Controllers-Generic%20HID%20%7C%20DirectInput%20%7C%20Xbox%20360-10B981?style=flat-square" alt="Generic HID, DirectInput and Xbox 360 controllers">
  <img src="https://img.shields.io/badge/Runtime-.NET%20Framework%204.x-6366F1?style=flat-square&logo=dotnet&logoColor=white" alt=".NET Framework 4.x runtime">
  <img src="https://img.shields.io/badge/Size-276%20KB%20standalone-0F172A?style=flat-square" alt="276 KB standalone executable">
  <img src="https://img.shields.io/badge/Updates-Signed%2C%20your%20choice-10B981?style=flat-square" alt="Signed updates that you control">
</p>

<p align="center">
  <a href="https://github.com/alimul-avro/AutoPad/releases/latest"><img src="https://img.shields.io/badge/Download%20portable%20ZIP-6366F1?style=for-the-badge&logo=windows11&logoColor=white" alt="Download AutoPad portable ZIP"></a>
  <a href="https://github.com/alimul-avro/AutoPad/releases/latest"><img src="https://img.shields.io/badge/Download%20AutoPad.exe-10B981?style=for-the-badge&logo=windows11&logoColor=white" alt="Download AutoPad.exe"></a>
</p>

<p align="center">
  <sub>v1.1.1 &nbsp;·&nbsp; Windows 10 / 11 x64 &nbsp;·&nbsp; 276 KB standalone exe &nbsp;·&nbsp; 144 KB zip &nbsp;·&nbsp; Offline unless you allow updates</sub>
</p>

---

<!-- intro:start -->
## Meet AutoPad Studio

AutoPad makes cheap, old and unbranded gamepads work in modern PC games. It reads almost any pad and shows it to games as a standard Xbox 360 controller.

<table>
<tr>
<td width="33%" valign="top"><strong>Works with almost any pad</strong><br />Generic HID and DirectInput controllers, with guided driver setup.</td>
<td width="33%" valign="top"><strong>No double input</strong><br />The original pad is hidden, so games see only one controller.</td>
<td width="33%" valign="top"><strong>Sticks the way you like</strong><br />Deadzones, curves and sensitivity for each stick, and one-click recalibration.</td>
</tr>
<tr>
<td width="33%" valign="top"><strong>Feel the bass</strong><br />Turns the bass of a game into rumble, and tests both motors.</td>
<td width="33%" valign="top"><strong>A profile for each game</strong><br />Switches by itself when a game opens, with remapping, macros and shortcuts.</td>
<td width="33%" valign="top"><strong>Updates on your terms</strong><br />Signed updates that install by themselves, if you want that. Every release says what changed.</td>
</tr>
</table>
<!-- intro:end -->

<!-- tour:start (made from the release notes and the tour on alimul-avro.github.io, so edit it there) -->
## What's new in v1.1.0

- **Internet Access switch.** AutoPad makes no connection until you allow it, and you can turn it off again in **Setup & System**. It contacts only GitHub, for updates and for the drivers you choose to download.
- **Update Automatically.** If you allow it, AutoPad looks for a new version once a day and installs it when you exit AutoPad.
- **Signed updates.** AutoPad installs an update only when it is signed with the project's own key, and keeps the old version if anything goes wrong.
- The update prompt shows what changed.

[Full release notes](https://github.com/alimul-avro/AutoPad/releases/tag/v1.1.0)

## Guided tour

Make any gamepad act like an Xbox 360 controller. **[Take the interactive tour](https://alimul-avro.github.io/projects/autopad/)**

<table>
<tr>
<td width="50%" valign="top">
<a href="https://alimul-avro.github.io/projects/autopad/"><img src="https://alimul-avro.github.io/home/img/tour/autopad-1-s.webp" width="100%" alt="AutoPad: The live view" /></a>
<p><strong>The live view.</strong> Everything about your controller on one screen.<br />
<strong>Is it ready?.</strong> Four tiles show the controller, the virtual pad, the profile and the drivers.<br />
<strong>Press a button, see it light up.</strong> Test every button, stick and motor before you open a game.<br />
<strong>Measure the delay.</strong> Input speed, average delay and jitter, measured live.<br />
<strong>One-click fixes.</strong> Test rumble, recalibrate drifting sticks or swap two players.<br />
<strong>Go deeper.</strong> Remapping, stick curves, macros and a profile for each game.</p>
</td>
<td width="50%"></td>
</tr>
</table>
<!-- tour:end -->

## Screenshot

<p align="center">
  <img src="docs/images/autopad-dashboard.png" width="860" alt="AutoPad Studio dashboard">
</p>

<p align="center">
  <sub><strong>Home · Live View</strong> — screenshot of the running Windows app. The window title in this capture shows the in-app v5.0 dashboard label.</sub>
</p>

---

## Download & install

Get the newest build from **[GitHub Releases](https://github.com/alimul-avro/AutoPad/releases/latest)**. Every release ships these files and a signed `SHA256SUMS.txt`:

| File | Size | Use |
| --- | --- | --- |
| `AutoPad-v1.1.1-win64-portable.zip` | 144 KB | Portable package with `AutoPad.exe`, `autopad.ico` and quick launcher `.bat` scripts |
| `AutoPad.exe` | 276 KB | Standalone x64 executable |

1. Download the **portable ZIP** and extract it to a folder, or download **`AutoPad.exe`** on its own.
2. Run `Open-AutoPad-UI.bat` (or `AutoPad.exe --ui`) to open the Studio dashboard.
3. On first run, if ViGEmBus is missing, AutoPad opens the **Setup & System** tab automatically. Its **Auto-Install / Repair ViGEmBus** and **Install / Enable HidHide** buttons download and launch the official installers (Windows asks for administrator approval) and confirm when **Drivers: All Ready**. You can also install [ViGEmBus](https://github.com/nefarius/ViGEmBus) or [HidHide](https://github.com/nefarius/HidHide) manually.
4. If Windows SmartScreen shows a warning, choose **More info → Run anyway** only if you trust the download.

**Requirements:** Windows 10 or Windows 11 (x64) with .NET Framework 4.x (included with Windows). No installer, Visual Studio or extra runtime is needed.

AutoPad makes its own settings file, `config.json`, next to `AutoPad.exe`. It stays on your PC.

---

## Internet access and updates

AutoPad is private by default. **It makes no connection until you allow it**, and you can turn that off again at any time in **Setup & System**:

| Control | What it does |
| --- | --- |
| **Internet Access** | Off: AutoPad never goes online. On: it contacts only GitHub, for updates and for the ViGEmBus and HidHide installers you choose to download. No usage data is sent. |
| **Update Automatically** | Looks for a new version once a day and installs it when AutoPad closes or starts again. |
| **Check for Updates** | Looks now, downloads the new version and shows what changed before it installs. |

- Every update must be signed with the project's own key. AutoPad refuses a file that is unsigned, changed or damaged, and keeps the old version when an install fails.
- Coming from v1.0.1? Its updater can install this version. Updates after that are signed.

---

## Why AutoPad?

Many generic, budget or legacy USB and Bluetooth gamepads ship without working Windows 10/11 drivers, get ignored by PC games that only recognize **XInput (Xbox 360)**, or suffer from double-input bugs and dead rumble motors.

AutoPad Studio turns almost any generic DirectInput or HID gamepad into a native virtual Xbox 360 controller, with guided driver setup, custom stick curves, per-game auto-profiles, audio-driven bass rumble and real-time latency telemetry — in a 276 KB native WinForms app.

### Highlights

- **Generic HID / DirectInput → Xbox 360 bridge.** Translates raw generic gamepads into a standard virtual Xbox 360 controller (`ViGEm` + `ControllerEngine`) so modern XInput PC games work out of the box. Built-in **HidHide** integration hides the raw device from games to eliminate double input and ghost button presses.
- **Guided setup and conflict checks.** The **Setup & System** tab checks ViGEm/HidHide readiness (`Drivers: All Ready`), flags conflicting input utilities, and can download and launch the official ViGEmBus and HidHide installers.
- **Live visualizer and speed telemetry.** Real-time Xbox 360 preview (`LB/LT`, `RT/RB`, D-Pad, `L3/R3`, `A/B/X/Y`) next to live **Input Speed (Hz)**, **Average Delay (ms)** and **Jitter (ms)** graphs.
- **Stick tuning, deadzones and recalibration.** Per-stick deadzone, anti-deadzone, response curve exponent, sensitivity scaling, Y-axis inversion and one-click **Recalibrate Sticks** for drifting or off-center thumbsticks.
- **Vibration, haptics and audio bass rumble.** Left/right motor testing, button vibration and **Audio Bass Rumble** that converts game audio bass into haptic feedback — even on controllers without native XInput rumble support.
- **Per-game profiles and co-op tools.** Automatic foreground game detection (`GameDetector`) switches profiles on the fly. Includes **Game Boost**, **Swap P1 ↔ P2**, **Desktop Mouse** mode and **Shortcuts / Macros**.
- **HUD overlay and tray.** Optional live overlay and HUD popup, Win autostart, and minimize-to-tray background mode.
- **Updates on your terms.** Separate switches for internet access and automatic updates. Updates are signed.

---

## Quick launch scripts

| Script | Command | Purpose |
| --- | --- | --- |
| `Start-AutoPad.bat` | `AutoPad.exe --silent` | Start AutoPad silently in the system tray |
| `Open-AutoPad-UI.bat` | `AutoPad.exe --ui` | Open the AutoPad Studio configuration dashboard |
| `Stop-AutoPad.bat` | `AutoPad.exe --stop` | Stop the running AutoPad background instance |
| `Probe-Rumble.bat` / `Test-Rumble.bat` | — | Probe and test controller vibration motors |

---

## Build from source

Requires Windows 10/11 (x64) with the built-in .NET Framework 4.x C# compiler (`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`). No Visual Studio or NuGet packages are needed.

```bat
Build-AutoPad.bat
```

Source files live in [`src/`](src/); `Build-AutoPad.bat` compiles them into `AutoPad.exe`.

## License

AutoPad is open source under the [MIT License](LICENSE).
