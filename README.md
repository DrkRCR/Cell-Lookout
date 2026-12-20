# Cell Lookout

A lightweight, native Windows floating desktop widget that displays battery levels for your laptop and connected Bluetooth gadgets in one place.

Built with **C# / WPF (.NET Framework 4.x)** and compiled with Windows' built-in `csc.exe` — no external SDKs, NuGet packages, or browser runtimes required.

## Features

- **Glanceable floating desktop widget** — translucent dark-glass card with draggable positioning (saved across restarts)
- **Laptop + Bluetooth battery monitoring** — reads laptop power via Win32 `GetSystemPowerStatus` and Bluetooth battery percentages via `SetupDiGetDevicePropertyW` (`DEVPKEY_Bluetooth_Battery`)
- **Device deduplication & auto-icons** — groups Bluetooth sub-nodes by container ID and assigns vector icons (laptop, headphones, earbuds, speaker, mouse, keyboard, gamepad, phone)
- **Battery Setup panel** — choose exactly which devices to display, search/filter paired gadgets, use quick presets (*Connected Only*, *Select All*, *Clear All*), and toggle auto-show for newly connected devices
- **Two layouts** — circular battery ring grid or compact horizontal list bars
- **System tray integration** — show/hide widget, toggle *Always on Top*, manual refresh, and low-battery balloon notifications
- **Auto-start & settings persistence** — settings saved to `%AppData%\BatteryWidget\settings.json`

## Build & Run

Requires Windows with .NET Framework 4.x (pre-installed on Windows 10/11).

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
.\BatteryWidget.exe
```

## Project Structure

- `Models.cs` — Device and widget settings models
- `SettingsStore.cs` — JSON config persistence, error logging, and Windows startup toggle
- `BatteryScanner.cs` — Win32 power & PnP/Bluetooth battery scanner
- `IconFactory.cs` — Vector device/UI geometries and dynamic system tray icon generator
- `RingControl.cs` — Custom circular battery progress ring control
- `SetupWindow.cs` — Device selection and preferences window
- `MainWindow.cs` — Floating widget window, layout switching, tray icon, and polling loop
- `Program.cs` — Single-instance entry point
- `build.ps1` — Build script using built-in `csc.exe`
