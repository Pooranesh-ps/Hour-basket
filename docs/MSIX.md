# Microsoft Store package

An assessment of publishing HourBasket as an MSIX package, and the design that came out of it. Checked in December 2026.

**Result: it works, with one capability that every desktop app in the Store uses, `runFullTrust`.** The Store signs packages for free, so no certificate has to be bought.

"Tested" below means tried with a real, signed trial package on GitHub's Windows Server 2025 machine by `scripts/test-msix.ps1`. "Documented" means Microsoft says so and nobody has tried it here. Nothing has been submitted to the Store.

## Findings

| | Question | Finding | Evidence |
| --- | --- | --- | --- |
| A | WinUI 3 packaging | The same files as the installer's go into the package, including the Windows App SDK. The compiled interface needs a second copy named `resources.pri`. The package is about 31 MB | Tested |
| B | Desktop programs | `EntryPoint="Windows.FullTrustApplication"` runs them with the user's normal rights. This needs `runFullTrust`, a restricted capability that must be explained when submitting | Tested; [documented](https://learn.microsoft.com/windows/uwp/packaging/app-capability-declarations) |
| C | Background tracker | It is a second program in the package. It keeps running after the dashboard closes, as in the installed version | Tested |
| D | Start at sign-in | Windows does not read a package's `Run` registry entry. A `windows.startupTask` in the manifest does the same, is off until the user turns it on, and appears in Task Manager. If the user turns it off there, the app cannot turn it on again | Setting tested, signing in not tested |
| E | Tray icon | Unchanged, including its menu and pause | Tested |
| F | Win32 functions | The front window, idle time, video playback, window events and process names work the same | Tested through the desktop tests |
| G | Database | The history is in `%LOCALAPPDATA%\Packages\<package>\LocalState`, which is the same folder inside and outside the package. See [below](#why-the-history-has-its-own-folder) | Tested |
| H | Updates | Windows refuses to update a running package unless it may close it. The Store does that. History and settings are kept. The tracker asks Windows to start it again afterwards, but after a forced update in the test Windows did not. Opening HourBasket or signing in starts it | Update tested. How a Store update behaves is not tested |
| I | Uninstalling | Windows closes the programs and deletes everything, **including the history**, without asking. The app cannot change this, so the Store page should mention "Export all data" | Tested |
| J | Browsers | A package's registry entries are hidden from browsers, so Native Messaging does not work. A direct connection on the same computer does, in Chrome, Edge, Brave and Firefox. See [below](#browsers) | Tested |

## Browsers

Browsers find a Native Messaging host through `HKEY_CURRENT_USER\Software\...\NativeMessagingHosts`. A package writes to a private copy of that part of the registry, and browsers do not see it. There were three ways forward:

| | How | Works | Problem |
| --- | --- | --- | --- |
| 1 | Turn off the private registry with `RegistryWriteVirtualization` and the `unvirtualizedResources` capability, and start the host through an execution alias | Yes, tested in all four browsers | Microsoft has to approve the capability for each app. Public reports from other developers show rejections under policy 10.6.3 in 2026. Windows also leaves the entries behind after uninstalling, and Windows 10 can only turn off all of the private registry |
| 2 | Ask the user to run a second installer | Not tried | It would be unsigned, which is the problem that the Store solves |
| 3 | The tracker listens on this computer only, and the extension connects to it | **Yes, tested in all four browsers** | The extension needs permission for `http://127.0.0.1/*` |

HourBasket uses the third. The installed version keeps Native Messaging, and the extension tries that first.

How the direct connection is protected:

- It listens on `127.0.0.1`, which other computers cannot reach.
- Browsers state where a connection comes from, and pages cannot change that. Only HourBasket's own extension ID is accepted in Chromium browsers. Firefox gives an extension a new ID on every computer, so any Firefox extension is accepted there.
- The tracker asks Windows which program is connecting. Browsers of other users on the same computer are refused.
- The same few messages are allowed as before: the domain of the current tab, and "are you there?". The answer says only whether tracking is on or paused.
- Another program of the same user could pretend to be a browser and report a wrong domain. It could already do more than that by changing the database file.

## Why the history has its own folder

By default, Windows redirects what a package writes under `AppData` into a private folder, but opens files that already exist there in place. If the installed version was used before, the package would open that version's database while keeping SQLite's log file in the private folder. That can lose or damage data. `LocalState` is never redirected.

On its first start, a package copies the history of an installed version and leaves the original alone.

## What the package does not contain

`HourBasket.BrowserHost.exe` and its manifests, because browsers cannot use them there.

## Before submitting

Only the owner of the app can do these:

1. Use the existing developer account in [Partner Center](https://partner.microsoft.com/dashboard). It covers more than one app.
2. Reserve the name "HourBasket" as a new app. "Product identity" then shows the values for `-Name`, `-Publisher` and `-PublisherDisplayName` of `scripts/build-msix.ps1`.
3. Put [the privacy policy](PRIVACY.md) at a public address. The repository is private, so it has to be somewhere else. The policy of another app does not fit, because it does not say what HourBasket records.
4. Explain `runFullTrust`: HourBasket is a desktop app that needs Win32 functions to see which window is in front.
5. Publish the extension in the browser stores. Each store gives it an ID, which has to be added to `BrowserSocketServer` and `extensions/native-host/chromium.json`.

Then `scripts/build-msix.ps1` makes the package. It does not need a certificate.

## Not known yet

- Whether Smart App Control accepts the package. Microsoft's description suggests that it accepts apps signed by the Store, but no page says so directly, and no test machine has it on.
- Whether the review accepts the app.
- Behaviour on a personal Windows 10 or 11 computer, and on ARM.
