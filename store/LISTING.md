# Store listing text

Text to paste into Partner Center when you submit the Store version. Nothing here is submitted for you.

**Name:** Controller Battery

**Short description (one line):**
See the battery level and charging state of your connected game controllers.

**Description:**
Controller Battery shows every game controller connected to your PC, with its battery percentage, whether it is charging, and how it is connected (USB or Bluetooth).

- PlayStation 4 and PlayStation 5 controllers, over USB or Bluetooth
- Xbox and Xbox-style controllers, where Windows provides a battery reading
- An optional, click-through overlay. Choose which controllers appear, move it across monitors, and adjust its size and opacity.
- Notes and overlay choices remembered by the controller's MAC address for PlayStation over USB or Bluetooth. Xbox notes may follow connection order.
- Stays in the system tray when you close the window
- Optional: start with Windows, only if you tick the box

The app checks for updates through the Microsoft Store. It sends no controller data or telemetry. Notes and overlay settings stay on your PC. It is open source (MIT licence): https://github.com/AdrinPaudel/controller-battery

Only a PS5 controller has been tested on real hardware so far. Xbox readings depend on the data Windows reports.

**What's new in this version (1.0.7):**
The overlay now comes back on its own within a moment when a full-screen game covers it, for example after you switch away and click back in. If it is still missing in a game, set the game to windowed full screen (borderless).

**Features list:** Battery percentage and charging state · USB and Bluetooth · Optional on-screen overlay · Notes per controller · Tray icon

**Category:** Utilities & tools

**Search terms:** controller, battery, ps5, dualsense, ps4, dualshock, xbox, gamepad, charge

**Screenshots:** `docs\screenshot.png` (Partner Center asks for at least one, 1366x768 or larger preferred; take a fresh one of the window at full size if it complains).

**Privacy policy:** Partner Center asks for a URL. Use the Privacy section of the README: https://github.com/AdrinPaudel/controller-battery#privacy

**Age rating:** answer the questionnaire "no" to everything: no user-generated content, no purchases, no online features.

**Why the app needs "runFullTrust":** it reads controller battery data straight from the game controllers' USB and Bluetooth reports, which the Store's sandbox does not allow. Reviewers sometimes ask for this note.
