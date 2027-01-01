# Controller Battery

A small Windows app that shows which game controllers are connected, their battery level and whether they are charging.

![Controller Battery on Windows with two sample readings and the native minimize, maximize, and close buttons](docs/screenshot.png)

![Controller Battery overlay over Fortnite gameplay: one controller at 80%, then two controllers with one charging](docs/Screenshot%202027-01-01%20220704.png)

**[Download the latest version](https://github.com/AdrinPaudel/controller-battery/releases/latest)** for Windows 10 and 11. Pick one:

| File | For you if |
| --- | --- |
| `ControllerBattery-Setup.exe` | You want it installed: you choose the folder, and it gets a Start menu entry (so Windows search finds it), a desktop shortcut (ticked by default), an optional "Start with Windows" and an uninstaller. |
| `ControllerBattery.exe` | You want a single file with nothing to install. Run it from anywhere. |

Windows downloads are available for the latest release. To build an older version, check out its [source tag](https://github.com/AdrinPaudel/controller-battery/tags) and run `build.cmd`.

Made by Adrin Paudel.


**Privacy policy:** [apps.paudeladrin.com.np/controller-battery/privacy-policy](https://apps.paudeladrin.com.np/controller-battery/privacy-policy) · **Terms of service:** [apps.paudeladrin.com.np/controller-battery/terms-of-service](https://apps.paudeladrin.com.np/controller-battery/terms-of-service)

## What it does

- PlayStation 4 and 5 controllers over USB or Bluetooth
- Xbox and Xbox-style controllers, where Windows provides a battery reading
- Stays in the tray when you close the window; quit from the tray icon
- Can start with Windows (in the tray), only if you tick that box
- Optional see-through overlay, chosen per controller. Set its size and opacity, and move it anywhere with **Move overlay**
- Pick **Move overlay** in the window or tray to drag the overlay, including to another monitor. Untick it when you are done to let clicks pass through again. You can choose **Reset overlay position** in the tray to return to the bottom-right corner of the primary monitor.
- A note for each controller: click its **Notes** cell and type
- Click a controller's name to see its MAC address. PlayStation notes and overlay ticks are remembered by that address, over USB or Bluetooth. Click the address to copy it. Windows gives no address for Xbox controllers, so their notes may follow the connection order.

## What it does not do

- No controllers that need x360ce or another emulator
- Many USB wireless receivers report no battery, so those show `?`
- PlayStation levels move in steps of 10%
- The overlay may not show over exclusive full-screen games. If it is missing in a game, set the game to windowed full screen (also called borderless)
- It does not update or remap your controller
- Only a PS5 controller has been tested on real hardware so far. Reports about other controllers are welcome.

To read a PlayStation controller over Bluetooth, the app switches it to its full report mode. A very old game may then ignore it until you reconnect it.

## Battery overlay

| One controller | Two controllers, one charging | Drag to move |
| :---: | :---: | :---: |
| <img src="docs/overlay-single.png" width="175" alt="A single controller at 80% battery"> | <img src="docs/overlay-two-charging.png" width="194" alt="Two controllers at 80% and 40%, with the second charging"> | <img src="docs/overlay-move.png" width="194" alt="Overlay with a blue outline and a Drag to move handle"> |

## Privacy

The Microsoft Store edition checks for updates through the Store. The installer and standalone EXE offer a one-time link to move to the Store edition for future updates. The app sends no controller data or telemetry. It saves overlay choices, size, opacity, position, and notes in `%APPDATA%\ControllerBattery`. If you tick **Start with Windows**, it also adds itself to your startup apps, and unticking removes it.

To remove it: if you installed it, uninstall it from Windows Settings. If you use the single file, untick **Start with Windows**, quit from the tray and delete the file. Either way, delete `%APPDATA%\ControllerBattery` if you also want your notes gone.

## "Windows protected your PC"

Neither file is code-signed (a certificate costs money every year), so Windows SmartScreen may warn you the first time. If you want to run it, choose **More info**, then **Run anyway**.

You can check that your download is the file published here. Compare this with the SHA-256 shown in the release notes:

```powershell
Get-FileHash .\ControllerBattery*.exe
```

## Build it yourself

You do not need to trust the download. Windows already has the compiler:

```powershell
git clone https://github.com/AdrinPaudel/controller-battery
cd controller-battery\pc-version
.\build.cmd
```

The installer is built from [installer.iss](installer.iss) with [Inno Setup 6](https://jrsoftware.org/isinfo.php), after the step above.

The Microsoft Store package (the same exe plus a manifest, in [store](store)) is built with `powershell -ExecutionPolicy Bypass -File store\build-store.ps1`, after the first step. It needs the Windows SDK. Fill in [store/identity.txt](store/identity.txt) first.

Tests (no controller needed):

```powershell
powershell -ExecutionPolicy Bypass -File tests\test.ps1
```

## Licence

[MIT](LICENSE). This is a free project made in spare time. It comes as it is, with no warranty and no promise of support, and I am not responsible for anything that happens when you use it. If you do not trust it, read the code and build it yourself.

Download it only from this repository's releases or the [download page on my website](https://apps.paudeladrin.com.np/controller-battery), and compare the SHA-256 hash in the release notes with your file.

Not made by or linked to Sony or Microsoft. PlayStation and Xbox are their trademarks.
