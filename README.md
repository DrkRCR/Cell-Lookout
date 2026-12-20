# Cell Lookout

A lightweight, native Windows floating desktop widget that displays battery levels for your laptop and connected Bluetooth gadgets in one place.

Built with **C# / WPF (.NET Framework 4.x)** and compiled with Windows' built-in `csc.exe` — zero external SDKs, NuGet packages, or browser runtimes required. The compiled binary is under **100 KB** and runs natively with a low RAM footprint.

![Cell Lookout floating desktop battery widget](assets/hero-widget.png)

---

## Features

### Battery Monitoring & Smart Tracking
- **Laptop + Bluetooth battery levels** — reads laptop power via Win32 `GetSystemPowerStatus` and Bluetooth battery percentages via `SetupDiGetDevicePropertyW` (`DEVPKEY_Bluetooth_Battery` + `DEVPKEY_Device_IsConnected`)
- **Device deduplication & auto-icons** — merges HFP/A2DP/AVRCP sub-nodes by container ID and assigns vector icons (laptop, headphones, earbuds, speaker, mouse, keyboard, gamepad, phone)
- **24-hour battery history & sparkline chart** — click any device tile to view its battery trend graph stored locally in `%AppData%\BatteryWidget\history.json`
- **Drain-rate & time-left estimates** — tracks `%` changes over time to estimate remaining runtime or time to full charge
- **Smart alerts** — low-battery toast notifications plus a laptop **unplug health alert** (default 80%, configurable up to 100%)

### Layouts & Themes
- **3 layouts** — switch effortlessly between **Grid Rings**, **Compact List** (horizontal bars), and **Mini Pill** (ultra-compact single-line strip)
- **4 themes** — **Dark Glass**, **AMOLED Black**, **Light Frost**, and **Windows Accent** (syncs with your Windows DWM accent color)
- **Desktop polish** — native DWM rounded corners, software rendering for dual-GPU stability, adjustable opacity, **Lock Position**, **Click-Through Mode**, **Corner-Snap presets**, **Auto-hide during full-screen**, and **Show in taskbar & Alt+Tab** toggle

![Cell Lookout 3 layouts and 4 themes](assets/layouts-themes.png)

### Battery Setup & Quick Actions
- **Battery Setup panel** — searchable checklist of all discovered devices to choose exactly what displays on the widget, with quick presets (*Connected Only*, *Select All*, *Clear All*, *Rescan*)
- **Quick Power Plan switcher** — click **This Laptop** to switch instantly between *Saver*, *Balanced*, and *High Perf* via `powercfg`
- **Bluetooth Settings shortcut** — one-click access from the widget header, tray menu, and Bluetooth device popups
- **Global hotkey** — press **`Ctrl+Alt+B`** anytime to toggle the widget
- **System tray & auto-start** — full tray menu controls, single-instance wakeup on re-launch, and optional Windows startup

![Cell Lookout battery details history popup and setup window](assets/history-popup.png)

---

## Build & Run

Requires Windows with .NET Framework 4.x (pre-installed on Windows 10/11).

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
.\BatteryWidget.exe
```

---

## Shortcuts & Data Paths

| Item | Value |
|---|---|
| Toggle Widget Hotkey | `Ctrl + Alt + B` |
| Settings File | `%AppData%\BatteryWidget\settings.json` |
| 24h History File | `%AppData%\BatteryWidget\history.json` |
| Error / Runtime Logs | `%AppData%\BatteryWidget\error.log` & `runtime.log` |

---

## Project Structure

- `Models.cs` — Device, theme, layout, and widget settings models
- `ThemePalette.cs` — Theme presets (`DarkGlass`, `AmoledBlack`, `LightFrost`, `AccentSync`)
- `HistoryStore.cs` — 24h battery sample logger and drain-rate estimator
- `SettingsStore.cs` — JSON config persistence, error logging, and Windows startup toggle
- `BatteryScanner.cs` — Fast Win32 power & PnP/Bluetooth battery scanner
- `IconFactory.cs` — Vector device/UI geometries and dynamic system tray icon generator
- `RingControl.cs` — Custom circular battery progress ring control
- `HistoryPopupWindow.cs` — Device detail popup with 24h sparkline chart and Power Plan switcher
- `SetupWindow.cs` — Device selection, theme/layout, hotkey, and alert preferences window
- `MainWindow.cs` — Floating widget window, tray icon, global hotkey, fullscreen monitor, and polling loop
- `Program.cs` — Single-instance entry point with IPC wakeup and software rendering
- `build.ps1` — One-command build script using built-in `csc.exe`
