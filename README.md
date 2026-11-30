# Lightweight RGB

A small, simple Windows tray app for the **Corsair K65 PLUS RGB** keyboard, unofficial and not affiliated with Corsair.

Choose a colour or an effect and it stays that way. The app starts with Windows, remembers your settings, and barely uses any CPU or memory. You don't need iCUE.

<!-- Screenshot placeholder: save a screenshot of the editor as docs/screenshot.png, then uncomment the next line. -->
<!-- ![The Lightweight RGB editor](docs/screenshot.png) -->
*Screenshot coming soon.*

## Features

- **Effects:** static colour, custom per-key colours, gradient, breathing, colour cycle, rainbow wave, reactive (keys light up when pressed), ripple, and off.
- **Per-key painting:** click or drag on the on-screen keyboard, or tick *Paint by pressing keys* and press the real keys. Right-click a key to copy its colour.
- **Brightness:** sets the keyboard's own hardware brightness.
- **Starts with Windows** in the system tray, and saves every change automatically.
- **Lightweight:** about 0.1% of one CPU core and around 50 MB of memory while it runs in the tray.
- **Exit** hands the keyboard back to its own built-in lighting.

## Requirements

- Windows 10 or 11, 64-bit. Tested on Windows 11.
- A Corsair K65 PLUS connected with its **USB cable**.
- The [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) to build it. Running it needs the .NET 10 Desktop Runtime, which the SDK includes.
- No other lighting app (iCUE, OpenRGB, SignalRGB) controlling the keyboard at the same time.

## Install

There are no ready-made downloads yet, so build it from source:

```powershell
git clone https://github.com/sudo-csmith/lightweight-rgb.git
cd lightweight-rgb
dotnet publish src\App -c Release -o "$env:LOCALAPPDATA\Programs\LightweightRGB"
& "$env:LOCALAPPDATA\Programs\LightweightRGB\LightweightRGB.exe"
```

The first time it runs, it opens the editor and turns on **Start with Windows**.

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
- **Signed downloads or an installer:** you build it yourself, and Windows SmartScreen may warn about the unsigned exe.

## Files

| What | Where |
|---|---|
| Settings | `%APPDATA%\LightweightRGB\settings.json` |
| Log (status changes and errors only) | `%APPDATA%\LightweightRGB\log.txt` |
| Start with Windows | Registry: `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`, value `LightweightRGB` |

## Uninstall

1. Right-click the tray icon, untick **Start with Windows**, then choose **Exit**.
2. Delete the folder you installed to (for example `%LOCALAPPDATA%\Programs\LightweightRGB`) and `%APPDATA%\LightweightRGB`.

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

## License

[MIT](LICENSE). This is unofficial software that talks to the keyboard through an undocumented protocol, and it has only been tested on one K65 PLUS over USB. Use it at your own risk.

Corsair, iCUE, K65 and Slipstream are trademarks of their respective owners, as is Windows. They're used here only to say which keyboard this app works with.
