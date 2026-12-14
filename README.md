# AutoPad

Lightweight Windows virtual controller, game-aware profile automation, HUD overlay, and controller haptics utility written in C# (.NET Framework 4.x / WinForms).

---

## Downloads & Releases

Download the ready-to-run build from **[GitHub Releases](../../releases)**:
- **`AutoPad-v1.0.0-win64-portable.zip`** — Portable package containing `AutoPad.exe`, `autopad.ico`, `config.json`, and launcher `.bat` scripts.
- **`AutoPad.exe`** — Standalone x64 executable (`277 KB`).

---

## Key Features

- **Virtual Controller & Device Hiding (`src/ViGEm.cs`, `src/HidHideHelper.cs`, `src/ControllerEngine.cs`):** Virtual gamepad emulation via ViGEm with HidHide support to prevent double-input conflicts.
- **Game Detection & Input Automation (`src/GameDetector.cs`, `src/InputAutomation.cs`):** Automatically detects running games and applies configured controller profiles.
- **Conflict Scanner (`src/ConflictScanner.cs`):** Detects conflicting input/remapper utilities and driver issues.
- **HUD Overlay & Haptics (`src/HudOverlay.cs`, `src/Haptics.cs`):** Lightweight on-screen HUD overlay and rumble/haptic feedback with `Probe-Rumble.bat` and `Test-Rumble.bat` diagnostic helpers.
- **Setup & Diagnostics (`src/SetupHelper.cs`, `src/MainForm.cs`):** Guided driver/setup helper and quick tray/silent launch controls.

---

## Quick Launch Scripts

| Script | Command | Purpose |
|---|---|---|
| `Start-AutoPad.bat` | `AutoPad.exe --silent` | Start AutoPad silently in the background |
| `Open-AutoPad-UI.bat` | `AutoPad.exe --ui` | Open the AutoPad configuration window |
| `Stop-AutoPad.bat` | `AutoPad.exe --stop` | Stop running AutoPad instance |
| `Probe-Rumble.bat` / `Test-Rumble.bat` | — | Probe & test controller haptics |

---

## Building from Source

Requires Windows 10/11 (x64) with built-in .NET Framework 4.x `csc.exe` (`C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`):

```bat
Build-AutoPad.bat
```
