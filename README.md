<picture>
  <source media="(prefers-color-scheme: dark)" srcset="docs/banner-dark.svg">
  <img alt="Lightweight RGB: lightweight lighting control for your keyboard. No vendor suite needed." src="docs/banner-light.svg" width="1280">
</picture>

# Lightweight RGB

A small, simple Windows tray app for the **Corsair K65 PLUS RGB** keyboard, unofficial and not affiliated with Corsair.

Choose a colour or an effect and it stays that way. The app can start with Windows, remembers your settings, and barely uses any CPU or memory. You don't need iCUE.

> **Unofficial:** not made by, affiliated with or endorsed by Corsair. It sends commands to your keyboard, so use it at your own risk; see the [Disclaimer](#disclaimer).

## Features

- **Effects:** static colour, custom per-key colours, gradient, breathing, colour cycle, rainbow wave, reactive (keys light up when pressed), ripple, and off.
- **Per-key painting:** click or drag on the on-screen keyboard, or tick *Paint by pressing keys* and press the real keys. Right-click a key to copy its colour.
- **Brightness:** sets the keyboard's own hardware brightness.
- **Starts with Windows** in the system tray if you want it to, and saves every change automatically.
- **Lightweight:** about 0.1% of one CPU core and around 50 MB of memory while it runs in the tray.
- **Exit** hands the keyboard back to its own built-in lighting.

## Requirements

- Windows 10 or 11, 64-bit. Tested on Windows 11.
- A Corsair K65 PLUS connected with its **USB cable**.
- Microsoft's free [.NET Desktop Runtime 10 (x64)](https://aka.ms/dotnet-core-applaunch?framework=Microsoft.WindowsDesktop.App&framework_version=10.0.0&arch=x64&rid=win-x64&os=win10&gui=true). If it's missing, the installer and the app both tell you and link to Microsoft's download.
- No other lighting app (iCUE, OpenRGB, SignalRGB) controlling the keyboard at the same time.

## Download

**You need Microsoft's free .NET Desktop Runtime 10 (x64).** If your PC doesn't have it:

- **Installer:** before installing, it says the runtime is missing and offers to open Microsoft's download. Setup still installs the app; start it once the runtime is installed.
- **Portable:** Windows shows Microsoft's own message, *"You must install .NET Desktop Runtime to run this application."*, with a **Download it now** button.

Both go straight to Microsoft's official [.NET 10 Desktop Runtime (Windows x64) download page](https://aka.ms/dotnet-core-applaunch?framework=Microsoft.WindowsDesktop.App&framework_version=10.0.0&arch=x64&rid=win-x64&os=win10&gui=true), which starts the download automatically (about 57 MB). You can also install it first from that link.

Get Lightweight RGB from the [Releases page](https://github.com/sudo-csmith/lightweight-rgb/releases). There are two ways to run it:

| Download | What it is |
|---|---|
| `LightweightRGB-<version>-setup.exe` | **Installer.** Installs for your Windows user only, without admin rights. Adds a Start menu shortcut and an uninstaller under Settings → Apps. |
| `LightweightRGB-<version>-portable.zip` | **Portable.** Unzip anywhere and run `LightweightRGB.exe`. Nothing is installed; to remove it, see [Uninstall](#uninstall). |
| `SHA256SUMS.txt` | Checksums, to check your download matches the release. |

**Not code-signed:** the downloads aren't signed with a code-signing certificate, so Windows SmartScreen may warn the first time you run them ("Windows protected your PC"). If you trust the download, choose **More info**, then **Run anyway**. You can compare the file with `SHA256SUMS.txt` first.

The first time the app starts, it asks whether to start with Windows. Nothing is added to startup unless you say yes.

## Use

- **Tray icon:** left-click opens the editor. Right-click to switch effects or brightness, toggle *Start with Windows*, or exit.
- **Editor:** pick an effect, two colours, the speed and the brightness. Changes show on the keyboard straight away and are saved automatically.
- Closing the editor leaves the app running in the tray.

## What it does NOT do

- **Other keyboards:** only the Corsair K65 PLUS is supported, and only over its USB cable. The wireless versions' USB IDs are included but untested, and Bluetooth isn't supported.
- **iCUE features:** no macros, key remapping, firmware updates, control-dial settings or Win Lock settings.
- **Onboard memory:** lighting isn't saved to the keyboard. While the app isn't running (PC off or asleep, or after Exit), the keyboard shows its own built-in lighting. Brightness is the exception: the keyboard keeps that.
- **Network access or tracking:** it makes no network connections and has no telemetry.
- **Keystroke logging:** the keypress effects and *Paint by pressing keys* need to know which key you pressed, so the app watches key presses only while one of those is in use. Keys are never stored or logged.
- **Startup without asking:** it's only added to Windows startup if you say yes, and you can turn that off from the tray icon.

## Files

| What | Where |
|---|---|
| Installed app (installer only) | `%LOCALAPPDATA%\Programs\LightweightRGB` |
| Settings | `%APPDATA%\LightweightRGB\settings.json` |
| Log (status changes and errors only) | `%APPDATA%\LightweightRGB\log.txt` |
| Start with Windows (only if you turn it on) | Registry: `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, value `LightweightRGB` |

## Uninstall

- **Installed with the installer:** open Settings → Apps → Installed apps, find **Lightweight RGB** and choose **Uninstall**. It closes the app, removes it with its shortcuts and startup entry, and asks whether to remove your settings too.
- **Portable:** right-click the tray icon, untick **Start with Windows**, choose **Exit**, then delete the app's folder and `%APPDATA%\LightweightRGB`.

## Build it yourself

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and [Inno Setup 6](https://jrsoftware.org/isdl.php). From the repository folder, run:

```powershell
.\build.ps1
```

It creates the installer, the portable zip and `SHA256SUMS.txt` in `dist\`. Official releases are built only by GitHub Actions from the tagged source ([workflow](.github/workflows/release.yml)), never on a personal PC.

The banner at the top of this page is drawn by `tools\make-banner.ps1`, which needs Microsoft Edge or Google Chrome to export the PNGs.

## Troubleshooting

- **"Keyboard not found":** close iCUE, OpenRGB or SignalRGB, and check the USB cable. The app keeps retrying on its own.
- **The Windows key does nothing:** the keyboard's Win Lock is on. Press **Fn + L** to switch it off.
- **Lighting froze or went dark:** choose **Exit** from the tray menu so the keyboard returns to its own lighting, then start the app again.

## Probe tool

`src/Probe` is a small console tool for checking how the keyboard responds. Exit Lightweight RGB first, because both use the same connection to the keyboard.

```powershell
dotnet run --project src\Probe            # list the keyboard's interfaces; read brightness, mode and layout
dotnet run --project src\Probe -- light   # also flash every key red, green, then blue
```

## Protocol notes

The K65 PLUS uses Corsair's undocumented "Bragi" USB HID protocol:

- Messages are 65-byte reports on the interface with usage page `0xFF42`, usage `0x01`. Byte 0 is the report ID (`0x00`), byte 1 is `0x08` (wired) or `0x09` (through the wireless receiver), and byte 2 is the operation.
- Operations: `0x01` set property, `0x02` get property, `0x0D` open endpoint, `0x05` close endpoint, `0x06` write first chunk, `0x07` write next chunk.
- Properties: `0x02` brightness (0–1000), `0x03` lighting mode (1 = keyboard's own, 2 = app-controlled), `0x41` layout (1 = ANSI).
- Colours go to endpoint `0x22` as `12 00`, then red, green and blue for each of 123 LED slots. Most slot numbers are the key's USB HID usage ID; the modifier keys use 105–111 and Fn uses 122.
- Replies: byte 2 repeats the operation, byte 3 is the status (0 = OK), and the value starts at byte 4 (little-endian).

## Credits

Protocol details were learned from [OpenRGB](https://openrgb.org)'s GPL-2.0 Corsair driver; no OpenRGB code is included.

## Disclaimer

- **Unofficial.** Lightweight RGB is an independent project. It is not made by, affiliated with or endorsed by Corsair.
- **Use at your own risk.** The app sends commands directly to your keyboard through an undocumented USB protocol, and it has only been tested on one K65 PLUS over USB. If the lighting misbehaves, choose **Exit** from the tray menu and the keyboard returns to its own lighting.
- **No warranty.** It's provided "as is", without warranty of any kind, under the [MIT License](LICENSE).
- **Trademarks.** Corsair, iCUE, K65 and Slipstream are trademarks of their respective owners, as is Windows. They're used only to say which keyboard this app works with.

## License

[MIT](LICENSE). The downloads include third-party notices for the .NET app host and Inno Setup; see [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
