<p align="center"><img src="assets/moon.png" width="88" alt=""></p>
<h1 align="center">ScreenOff</h1>
<p align="center">Turn off your displays while Windows keeps working. Press Esc or a custom shortcut to return.</p>
<p align="center">
  <a href="https://github.com/DogeOne/ScreenOff/releases/latest/download/ScreenOff.exe"><b>Download ScreenOff.exe</b></a>
  &nbsp;·&nbsp; <a href="https://github.com/DogeOne/ScreenOff/releases/latest">Release notes and SHA-256</a>
  &nbsp;·&nbsp; <a href="README.md">中文</a>
</p>

For Windows 10 and 11 desktops and laptops. Use it during downloads, builds, offline rendering or background scripts. No installation or administrator privileges required. Available in English and Chinese.

> **Your desktop stays accessible.** Press **Win + L** for privacy. While locked, ScreenOff leaves the displays to Windows and keeps requesting that the PC stay awake. It exits when you unlock.

<p align="center"><img src="assets/settings-en.png" width="484" alt="Restore shortcut and startup settings"></p>

## Quick start

1. Open **ScreenOff.exe**. The first run shows settings.
2. Keep **Esc**, or click the blue shortcut area and press a new key combination.
3. Choose **Save and turn off displays** for a 1.5-second delay before the screens turn off, or **Save only**. Later launches skip settings unless you select **Show settings on every launch**.
4. To change your shortcut later, hold **Shift** when launching or run `ScreenOff.exe --settings`.

You usually don't need to change your power plan. The settings window shows the current power source and sleep timeout. Select **Power settings** to open Windows Settings. ScreenOff leaves your plan unchanged.

| Action | Shortcut or command |
| --- | --- |
| Restore | Esc, F1–F11, F13–F24, or Ctrl and/or Alt plus a letter or top-row digit. Optional Shift on function keys and chords |
| Backup | Ctrl + Alt + B, falling back to Ctrl + Shift + F11. Check the settings window |
| Other ways to exit | Double-click the tray icon or run `ScreenOff.exe --restore` |
| Check without turning off the displays | `ScreenOff.exe --check` |

ScreenOff checks for registered global shortcuts when saving and starting. Local shortcuts inside other apps may still conflict. F12, Alt + F4, Windows-key combinations and plain letters or numbers are unavailable. Some keyboards require Fn to send function keys.

## Requirements and limitations

- A local desktop running Windows 10 or 11 and [.NET Framework 4.8 or later](https://learn.microsoft.com/en-us/dotnet/framework/get-started/system-requirements). One AnyCPU executable supports 32-bit and 64-bit runtimes. ARM64 and specific dock or display setups are unverified.
- **For long tasks, plug in and leave the lid open.** ScreenOff [requests that Windows prevent idle sleep](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-setthreadexecutionstate). Windows may still sleep on battery, especially with [Modern Standby](https://learn.microsoft.com/en-us/windows-hardware/design/device-experiences/prepare-software-for-modern-standby). Lid, manual sleep and low battery actions still apply. ScreenOff exits when Windows reports sleep, hibernation or resume.
- **You can't select a single display.** The [Windows monitor power command](https://learn.microsoft.com/en-us/windows/win32/menurc/wm-syscommand) applies to all displays and needs no DDC/CI or black overlay. External monitors may show “No signal” or switch inputs with auto-select or a linked KVM. App windows may move when some DisplayPort (DP) monitors wake from deep sleep.
- **Monitor audio may cut out.** If your monitor speakers or headphones use HDMI or DP audio, use the PC's audio jack or a USB sound card connected directly to the PC for uninterrupted sound.
- **Live capture may freeze or go black.** This can affect recording, broadcasting, image-based automation and some remote control or streaming apps. ScreenOff cannot start in a Windows Remote Desktop session.
- Input, drivers or automation can wake the display. ScreenOff retries only after [Windows reports an off-to-on transition](https://learn.microsoft.com/en-us/windows/win32/power/power-setting-guids). Frequent wakes delay retries. Use the restore shortcut to exit if continuous input keeps the display on.
- The primary shortcut ignores input Windows marks as simulated. Simulated key combinations can still trigger the backup. Secure desktops and exclusive input can limit shortcuts.

## Privacy and development

Saving preferences writes only the shortcut and startup option to `%LOCALAPPDATA%\ScreenOff\settings.ini`. The app does not log keystrokes, hardware IDs or wake history. It makes no network requests and installs no service. The executable is unsigned, so SmartScreen may appear on first launch. SHA-256 checksums are available on the release page.

Run these commands from the source folder in a Windows command prompt.

```bat
build.cmd
build.cmd test
build.cmd test --desktop
```

The output is `dist\ScreenOff.exe`. Tests run under AnyCPU and x86. The optional desktop suite temporarily registers shortcuts and simulates display output. Close running instances first. Tests do not send power commands to physical displays.

`--check` checks desktop access, hotkeys and power notification registration without testing physical hardware. Exit codes are 0 for success, 1 for an environment or registration error, 2 for another instance or no session to restore, 3 for invalid preferences and 64 for invalid arguments.
