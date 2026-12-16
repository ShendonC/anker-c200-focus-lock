# Anker C200 Focus Lock

A tiny (~30 KB), zero-dependency Windows system-tray utility that locks manual focus on the **Anker PowerConf C200** (and any other UVC webcam supporting `IAMCameraControl`) via native DirectShow.

## Why this exists

On Windows, the Anker PowerConf C200's autofocus tends to hunt or reset whenever video apps (Google Meet, Microsoft Teams, Discord, OBS, Zoom, etc.) open the camera — even if you previously disabled autofocus in AnkerWork.

**Anker C200 Focus Lock** talks directly to the Windows DirectShow `IAMCameraControl` UVC interface to:

- Lock focus in **manual mode** at your exact preferred distance.
- Run a **continuous guard** (every 1.5s) that silently reapplies your locked focus if Meet/Teams/Discord/AnkerWork resets it.
- **Capture current AF & Lock**: let autofocus nail your face once, then freeze that exact value.
- **Fine-tune focus** with a live slider and `-5 / -1 / +1 / +5` nudge buttons.
- **Sit quietly in the system tray** with a status-colored icon (green = locked, amber = autofocus, red = disconnected) and optional *Start minimized with Windows* (`HKCU\...\Run`).

## Features

- **Zero external dependencies**: pure C# compiled with the built-in Windows `.NET Framework 4.x` compiler (`csc.exe`) — no .NET SDK or runtime install needed.
- **Single ~30 KB executable**: portable, fast, low-memory.
- **Multi-camera support**: auto-selects `Anker PowerConf C200`, or pick any UVC camera with hardware focus control.
- **Persistent config**: saved to `%APPDATA%\AnkerC200FocusLock\config.ini`.

## Quick Start

### Option 1: Download Prebuilt `.exe`
Grab `AnkerC200FocusLock.exe` from the [Releases](../../releases) page and run it.

### Option 2: Build from Source (1 command, no SDK required)
Requires Windows 10/11 (uses the built-in `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`):

```powershell
.\build.ps1
```

This produces `AnkerC200FocusLock.exe` in the repository root.

## Command-Line Flags

- `--minimized` — starts directly in the system tray (used automatically when *Start minimized with Windows* is checked).

## Project Structure

- `Program.cs` — Single-instance mutex, DPI awareness, `--minimized` flag handling.
- `DirectShowCamera.cs` — Native COM interop for `ICreateDevEnum`, `IPropertyBag`, and `IAMCameraControl` (`CameraControl_Focus`).
- `AppConfig.cs` — INI persistence (`%APPDATA%\AnkerC200FocusLock\config.ini`) and Windows startup registry toggle.
- `MainForm.cs` — Dark-themed WinForms UI, focus slider, continuous guard timer, and system tray menu.
- `build.ps1` — One-shot PowerShell build script using `csc.exe`.

## License

MIT — see [LICENSE](LICENSE).
