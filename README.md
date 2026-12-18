# Controller Battery

A small Windows app that shows which game controllers are connected, their battery level and whether they are charging.

![The app window with two controllers](docs/screenshot.png)

**[Download the latest version](https://github.com/AdrinPaudel/controller-battery/releases/latest)** for Windows 10 and 11. Pick one:

| File | For you if |
| --- | --- |
| `ControllerBattery-Setup.exe` | You want it installed: you choose the folder, and it gets a Start menu entry (so Windows search finds it), an optional desktop shortcut and an uninstaller. |
| `ControllerBattery.exe` | You want a single file with nothing to install. Run it from anywhere. |

Made by Adrin Paudel.

## What it does

- PlayStation 4 and 5 controllers over USB or Bluetooth
- Xbox and Xbox-style controllers, where Windows provides a battery reading
- Stays in the tray when you close the window; quit from the tray icon
- Can start with Windows (in the tray), only if you tick that box
- Optional see-through popup in the bottom right corner, chosen per controller and resizable
- A note for each controller

## What it does not do

- No controllers that need x360ce or another emulator
- Many USB wireless receivers report no battery, so those show `?`
- PlayStation levels move in steps of 10%
- The popup may not show over exclusive full-screen games
- It does not update or remap your controller
- Only a PS5 controller has been tested on real hardware so far. Reports about other controllers are welcome.

To read a PlayStation controller over Bluetooth, the app switches it to its full report mode. A very old game may then ignore it until you reconnect it.

## Privacy

The app never connects to the internet and collects nothing. It saves your popup choices and notes in `%APPDATA%\ControllerBattery`. If you tick **Start with Windows**, it also adds itself to your startup apps, and unticking removes it.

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
cd controller-battery
.\build.cmd
```

The installer is built from [installer.iss](installer.iss) with [Inno Setup 6](https://jrsoftware.org/isinfo.php), after the step above.

Tests (no controller needed):

```powershell
powershell -ExecutionPolicy Bypass -File tests\test.ps1
```

## Licence

[MIT](LICENSE). Not made by or linked to Sony or Microsoft. PlayStation and Xbox are their trademarks.
