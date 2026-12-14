# G710+ Remapper

Remaps the **Logitech G710+** G1-G6, M1, M2, M3 and MR keys on Windows, without Logitech's software.
A small tray app for Windows 10/11, using the .NET Framework 4.8 built into Windows. There's nothing to install.

**Download:** grab `G710Remap.exe` from the [Releases](../../releases) page.

## Setup

1. Close or uninstall Logitech Gaming Software if you have it; it fights over the G-keys.
2. Put `G710Remap.exe` anywhere (for example `Documents\Tools`) and run it.
   Windows SmartScreen may warn because the exe isn't signed: **More info → Run anyway**.
3. The status line turns green ("Connected"). Press a G-key and the "Last key" line shows it.
4. Tick **Start with Windows** to keep it running. It lives in the tray; closing the window keeps it
   running. Right-click the tray icon → **Exit** to quit.

## How it works

- 3 banks of G1-G6. By default M1/M2/M3 switch banks, and the M LED shows the active bank.
- M1, M2, M3 and MR can each be set to anything instead (the "M1 / M2 / M3 / MR" tab).
- Actions: a key or combo (held while the G-key is held), a macro sequence, typing text, running a
  program / opening a file or URL, or switching bank.
- Bank 1 defaults to F13-F18: keys no physical keyboard has, ideal for game keybinds and for
  AutoHotkey if you want to script further.
- **Old look** (at the bottom) switches from the orange and dark grey window to plain Windows colours, and **Newer font** to Segoe UI.
- Settings are saved in `%APPDATA%\G710Remap\config.ini`.

## Known limits

- While the app isn't running, the G-keys do nothing. They won't go back to typing 1-6 until you
  unplug and replug the keyboard.
- Windows blocks keys sent to apps running as administrator unless this app also runs as administrator.
- Some anti-cheat games ignore software-injected keys.
- The keyboard's own MR on-the-fly macro recording is replaced by whatever you assign to MR.
- If the G-keys start typing 1-6 again (for example after sleep), click **Re-initialize keyboard**.
  It also does this by itself after resume and on reconnect.

## Building it yourself

No Visual Studio needed. The C# compiler ships with Windows:

```
C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /target:winexe /optimize+ /out:G710Remap.exe /r:System.Windows.Forms.dll /r:System.Drawing.dll src\*.cs
```

## Credits

The G710+ HID protocol (which reports to send and how the keys are reported) comes from
[Wattos/logitech-g710-linux-driver](https://github.com/Wattos/logitech-g710-linux-driver),
[halo/g710plus](https://github.com/halo/g710plus) and
[jk8978/logitech-g710-macos](https://github.com/jk8978/logitech-g710-macos).
This is a separate Windows implementation; no code was copied from them.

Written with the help of an AI coding assistant, directed and tested by me on my own keyboard.

Not affiliated with Logitech. MIT licensed (see [LICENSE](LICENSE)).
