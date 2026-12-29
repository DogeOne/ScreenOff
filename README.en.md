<p align="center"><img src="assets/moon.png" width="88" alt=""></p>
<h1 align="center">ScreenOff</h1>
<p align="center">Turn off your displays while Windows keeps working. Press Esc or a custom shortcut to return.</p>
<p align="center">
  <a href="https://github.com/DogeOne/ScreenOff/releases/latest/download/ScreenOff.exe"><b>Download ScreenOff.exe</b></a>
  &nbsp;·&nbsp; <a href="https://github.com/DogeOne/ScreenOff/releases/latest">Release notes and SHA-256</a>
  &nbsp;·&nbsp; <a href="README.md">中文</a>
</p>

A portable utility for local Windows 10 and 11 desktops. No installer, service or administrator privileges required. Available in English and Chinese.

> **Your desktop stays accessible.** Use the Windows lock screen for privacy. Locking Windows ends the ScreenOff session.

<p align="center"><img src="assets/settings-en.png" width="484" alt="Restore shortcut and startup settings"></p>

## Quick start

1. Open **ScreenOff.exe**. The first run shows settings.
2. Keep **Esc**, or click the blue shortcut area and press a new key combination.
3. Choose **Save only** or **Save and turn off displays**. Later launches turn off the displays directly unless you select **Show settings on every launch**.
4. To change your shortcut later, hold **Shift** when launching or run `ScreenOff.exe --settings`.

| Action | Shortcut or command |
| --- | --- |
| Restore | Esc, F1–F11, F13–F24, or Ctrl and/or Alt plus a letter or top-row digit. Optional Shift on function keys and chords |
| Backup | Ctrl + Alt + B, falling back to Ctrl + Shift + F11. Check the settings window |
| Other ways to exit | Double-click the tray icon or run `ScreenOff.exe --restore` |
| Check without turning off the displays | `ScreenOff.exe --check` |

ScreenOff checks for registered global shortcuts when saving and starting. Local shortcuts inside other apps may still conflict. F12, Alt + F4, Windows-key combinations and plain letters or numbers are unavailable. Some keyboards require Fn to send function keys.

## Requirements and limitations

- A local desktop running Windows 10 or 11 and [.NET Framework 4.8 or later](https://learn.microsoft.com/en-us/dotnet/framework/get-started/system-requirements). One AnyCPU executable supports 32-bit and 64-bit runtimes. ARM64 and specific dock or display setups are unverified.
- The [Windows monitor power command](https://learn.microsoft.com/en-us/windows/win32/menurc/wm-syscommand) applies to the desktop as a whole. Individual monitor selection is unavailable. The utility does not draw a black overlay, switch display outputs or require DDC/CI. External displays may briefly show “No signal”.
- ScreenOff [requests that Windows prevent idle sleep](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-setthreadexecutionstate) while running. It leaves your power plan, manual sleep, lid and critical battery actions intact. Battery consumption continues.
- Input, drivers or automation can wake the display. ScreenOff retries after a reported off-to-on transition, backs off during rapid wakes and may wait for a pause in continuous input. Displays can light up temporarily. If power notifications are missing, it avoids blind retries. Exit with the shortcut if the monitor stays on.
- A temporary keyboard hook ignores events Windows marks as injected for the primary shortcut. The independent Windows backup hotkey can still respond to simulated chords. Secure desktops and exclusive input can limit shortcuts. Remote Desktop sessions are unsupported.

## Privacy and development

Saving preferences writes only the shortcut and startup option to `%LOCALAPPDATA%\ScreenOff\settings.ini`. The app does not log keystrokes, hardware IDs or wake history. It makes no network requests. Release binaries are unsigned. SHA-256 checksums are available on the release page.

Run these commands from the source folder in a Windows command prompt.

```bat
build.cmd
build.cmd test
build.cmd test --desktop
```

The output is `dist\ScreenOff.exe`. Tests run under AnyCPU and x86. The optional desktop suite temporarily registers shortcuts and simulates display output. Close running instances first. Tests do not send power commands to physical displays.

`--check` checks desktop access, hotkeys and power notification registration without testing physical hardware. Exit codes are 0 for success, 1 for an environment or registration error, 2 for another instance or no session to restore, 3 for invalid preferences and 64 for invalid arguments.
