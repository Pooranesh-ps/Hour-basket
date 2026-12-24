# Release readiness

State of version 0.1.0 on 24 December 2026. The words mean:

- **Tested on Windows:** a published build did this on a GitHub machine, on Windows Server 2025 or Windows 11.
- **Unit tested:** the rules were tested with simulated time and data.
- **Not verified:** nobody has tried it. Nobody has used HourBasket on a personal computer yet.

## Verdict

The app is ready for its first user, not for the public. Three things stand between it and the Microsoft Store: a week of real use on a personal computer, the owner's Store account, and the browser extensions in their stores.

## Release blockers that were found and fixed

| Problem | Now | Evidence |
| --- | --- | --- |
| A damaged database lost its newest entries, because the log file next to it was deleted | The damaged file keeps its log, and a new history starts | Unit tested |
| Upgrading the database had no way back | A copy is made first | Unit tested |
| A database that could not be opened made the app close without a word | A message explains it and says where the history is | Tested on Windows |
| Tracking stayed off after an update until the next sign-in | The installer starts it again | Tested on Windows |
| The extension reported websites before the user agreed | It asks first, and reports nothing until then | Tested in Chrome, Edge, Brave and Firefox |
| Memory of the tracker grew steadily | It starts at a third of the size and stays at about 5 MB | [Measured](PERFORMANCE.md) |
| The dashboard sometimes did not open, because a Windows App SDK check failed now and then | The app has its own check | Tested on Windows: 87 failures in about 835 starts before, none in 736 after, with three copies starting at a time |
| No free way to sign the installer | A Microsoft Store package, which Microsoft signs | [Tested on Windows](MSIX.md) |

## What is ready

| Part | Evidence |
| --- | --- |
| Counting apps, idle time, video, lock and pause | Tested on Windows with real windows and a stopwatch |
| Websites in Chrome, Edge, Brave and Firefox, never counted twice | Tested on Windows with the real browsers |
| Every page in light and dark, keyboard access, Microsoft's automatic accessibility checks | Tested on Windows |
| Daily limits | Rules unit tested. Settings and the reminder on the screen tested on Windows Server 2025 |
| Installer: install, update, uninstall, and updating from TimeTrace | Tested on Windows Server 2025 and Windows 11 |
| Store package: install, browsers, tray, update, uninstall | Tested on Windows Server 2025 |
| Low memory and processor use | Measured side by side with the earlier version |

## Not verified

- A normal day on a personal Windows 10 or Windows 11 computer. No test ran on Windows 10 at all.
- Sleep, sign-out, and starting at a real sign-in.
- Listening with Narrator, contrast themes, larger text, and moving between screens with different scaling.
- Battery use, and more than 45 minutes of tracking without a break.
- Whether Smart App Control accepts the Store package.
- Whether the Store review accepts the app.

## Known limits

- The installer from this repository is unsigned. Windows warns about it, and Smart App Control blocks it. The Store version avoids this.
- Firefox forgets the extension when it restarts, until the extension is signed by Mozilla.
- After an update that a test forced, tracking in the Store version stopped until HourBasket was opened. The Store's own updates may behave differently.
- Windows deletes the history of the Store version when it is uninstalled. "Export all data" is the way to keep it.
- The database is not encrypted.

## What only the owner can do

1. **Use it for a week.** Install the package or installer, then go through [the checks by hand](TESTING.md#check-by-hand).
2. **Reserve the name "HourBasket"** in the existing developer account, in [Partner Center](https://partner.microsoft.com/dashboard), and pass on the values under "Product identity". They are not secret.
3. **Choose a public address for the privacy policy.** [PRIVACY.md](PRIVACY.md) is the text. The repository is private, so it needs another place.
4. **Publish the extensions.** Edge Add-ons and Firefox Add-ons are free. The Chrome Web Store asks a registration fee once.
5. **Submit.** [MSIX.md](MSIX.md#before-submitting) lists the steps and what has to be filled in. The texts and pictures are drafted for the [Microsoft Store](store/MICROSOFT_STORE.md) and the [extension stores](store/BROWSER_EXTENSIONS.md).

If the Store refuses the name, it appears in the project names, the manifests and the texts. A search for `HourBasket`, `hourbasket` and `HOURBASKET` finds every place.

## Security and privacy

- No account, server, analytics or connection to the internet. The direct browser connection of the Store version listens on this computer only.
- The extension asks for no access to page contents. Only a domain leaves it.
- Requests from browsers are limited to two harmless kinds, in size and in number, and are never run or used as a path.
- No administrator rights are needed. Smart App Control and other Windows protections were left alone throughout.
- No keys, passwords or personal history are in the repository. The certificate for package tests is made on the test machine and disappears with it.
