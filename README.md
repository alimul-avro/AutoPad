<p align="center">
  <img src="docs/images/autopad-logo.png" alt="AutoPad Logo" width="112">
</p>

<h1 align="center">AutoPad Studio</h1>

<p align="center">
  <strong>Universal Windows Controller Driver, Remapper, Haptics &amp; Profile Hub</strong><br>
  Built for <strong>all gamepads</strong> — especially <strong>generic, unbranded, and hard-to-find-driver USB/HID controllers</strong>.
</p>

<p align="center">
  <img src="https://img.shields.io/badge/Platform-Windows%2010%20%2F%2011%20x64-0078D4?style=flat-square&logo=windows" alt="Windows 10/11 x64">
  <img src="https://img.shields.io/badge/Controllers-Generic%20HID%20%7C%20DirectInput%20%7C%20Xbox%20360-10B981?style=flat-square" alt="Universal Controllers">
  <img src="https://img.shields.io/badge/Runtime-.NET%20Framework%204.x%20(277%20KB)-6366F1?style=flat-square" alt="277 KB Native WinForms">
</p>

---

## Why AutoPad? (Built for Generic & Hard-to-Find-Driver Controllers)

Many generic, budget, or legacy USB/Bluetooth gamepads ship without working Windows 10/11 drivers, get ignored by modern PC games that only recognize **XInput (Xbox 360)**, or suffer from double-input bugs and dead rumble motors.

**AutoPad Studio** turns virtually **any generic DirectInput / HID gamepad** into a native **Xbox 360 controller** on Windows — with guided driver setup, custom stick curves, per-game auto-profiles, audio-driven bass rumble, and real-time latency telemetry in a **277 KB** standalone app.

---

## Screenshot

<p align="center">
  <img src="docs/images/autopad-dashboard.png" alt="AutoPad Studio v5.0 Dashboard" width="840">
</p>

---

## Downloads & Releases

Download the ready-to-run build from **[GitHub Releases](../../releases)**:
- **`AutoPad-v1.0.0-win64-portable.zip`** — Portable package containing `AutoPad.exe`, `autopad.ico`, `config.json`, and quick launcher `.bat` scripts.
- **`AutoPad.exe`** — Standalone x64 executable (`277 KB`).

---

## Key Features

- **Universal Generic Controller → Xbox 360 Bridge (`ViGEm` + `HidHide`)**
  - Translates raw **HID / DirectInput** generic gamepads into a standard virtual **Xbox 360** controller (`src/ViGEm.cs`, `src/ControllerEngine.cs`) so every modern PC game works out of the box.
  - Built-in **HidHide** integration (`src/HidHideHelper.cs`) hides the raw generic device from games to eliminate double-input / ghost button presses.
  - Guided **Setup & System** helper (`src/SetupHelper.cs`) + **Conflict Scanner** (`src/ConflictScanner.cs`) check ViGEm/HidHide driver readiness (`Drivers: All Ready`) and warn on conflicting input utilities.
- **Live Controller Visualizer, Speed & Jitter Telemetry (`Home · Live View`)**
  - Real-time Xbox 360 input preview (`LB/LT`, `RT/RB`, `D-Pad`, `L3/R3`, `A/B/X/Y`) alongside live **Input Speed (`Hz`)**, **Avg Delay (`ms`)**, and **Jitter (`ms`)** graphing.
- **Stick Tuning, Deadzones & Recalibration (`Sticks · Aiming`)**
  - Per-stick deadzone, anti-deadzone, response curve exponent, sensitivity scaling, Y-axis inversion, and one-click **Recalibrate Sticks** for drifting or off-center generic thumbsticks (`StickMath`).
- **Vibration, Haptics & Audio Bass Rumble (`Vibration · Haptics`)**
  - Left/right motor testing (`Test Rumble`, `Silence Motors`), **Button Vibration**, and **Audio Bass Rumble** that converts PC game audio bass into haptic feedback — even on controllers lacking native XInput rumble support (`src/Haptics.cs`).
- **Per-Game Auto-Profiles & Co-op Player Swap (`Games · Profiles`)**
  - Automatically detects the active foreground game (`src/GameDetector.cs`), switches profiles on the fly, supports **Game Boost**, **Swap P1 <-> P2**, **Desktop Mouse** mode, and **Shortcuts / Macros** (`src/InputAutomation.cs`).
- **HUD Overlay & System Tray (`src/HudOverlay.cs`)**
  - Optional **Live Overlay** / **HUD Popup**, **Win Autostart**, and **Minimize to Tray** silent background mode.

---

## Quick Launch Scripts

| Script | Command | Purpose |
|---|---|---|
| `Start-AutoPad.bat` | `AutoPad.exe --silent` | Start AutoPad silently in the system tray |
| `Open-AutoPad-UI.bat` | `AutoPad.exe --ui` | Open the AutoPad Studio configuration dashboard |
| `Stop-AutoPad.bat` | `AutoPad.exe --stop` | Stop the running AutoPad background instance |
| `Probe-Rumble.bat` / `Test-Rumble.bat` | — | Probe & test controller vibration motors |

---

## Building from Source

Requires Windows 10/11 (x64) with the built-in .NET Framework 4.x C# compiler (`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`) — zero Visual Studio or NuGet dependencies required:

```bat
Build-AutoPad.bat
```
