# Installation

HourBasket needs 64-bit Windows 11, or Windows 10 version 2004 or later. It installs for you only and never asks for administrator rights.

## Install

1. Get `HourBasket-Setup-<version>.exe` from a release, or [build it](DEVELOPMENT.md#build-the-installer).
2. Run it and choose whether tracking should start when you sign in.
3. Open **HourBasket** from the Start menu. The tray icon shows that tracking is on.

### The installer is not signed

A code signing certificate costs money, so Windows does not recognise the publisher:

- **SmartScreen** shows "Windows protected your PC". **More info**, then **Run anyway**, continues.
- **Smart App Control**, on some Windows 11 computers, blocks unsigned apps completely and cannot make an exception for one app. HourBasket cannot run there until it is signed or published through the Microsoft Store. You can see whether it is on under **Windows Security > App & browser control**.

## Add the browser extension

Without the extension, a browser counts as one app. The extension adds the websites inside it. It is not in the browser stores yet, so it is loaded from HourBasket's folder.

**Chrome, Edge and Brave**

1. In HourBasket, open **Settings** and choose **Open extension folder**.
2. In the browser, open `chrome://extensions`, `edge://extensions` or `brave://extensions`.
3. Turn on **Developer mode**, choose **Load unpacked** and pick the `chromium` folder.
4. The extension opens a page that explains what it records. Choose **Allow website tracking**. Until then it reports nothing.
5. Select the HourBasket icon in the browser. It should say "Tracking websites".

**Firefox**

Firefox only keeps signed extensions. To try it until Firefox restarts, open `about:debugging#/runtime/this-firefox`, choose **Load Temporary Add-on** and pick `manifest.json` in the `firefox` folder. Then choose **Allow website tracking** on the page it opens.

## Update

Run the new installer. If you had TimeTrace, HourBasket's earlier name, it replaces it and stays in the same folder. It closes HourBasket, replaces it and keeps your history. Then reload the extension on the browser's extensions page.

## Uninstall

Use **Settings > Apps > Installed apps**. It removes the program, the sign-in entry and the browser registration, and asks whether to delete your history. Remove the extension in your browser.

## If something is wrong

| Problem | Try |
| --- | --- |
| The extension says HourBasket is not running | Open HourBasket, then open the extension again |
| The extension cannot find HourBasket | Install HourBasket with the installer, then restart the browser |
| Nothing is recorded | Check that tracking is not paused, and look at `%LOCALAPPDATA%\HourBasket\tracker.log` |
