# Build progress

Updated 24 December 2026.

**Current phase:** HourBasket 1.0.0 (called TimeTrace until 24 December) is built and tested on GitHub's Windows machines, as an installer and as a Microsoft Store package. What remains needs a personal computer, the owner's Store account, or the browser stores. [Release readiness](RELEASE_READINESS.md) has the details.

## Status

| Part | Implemented | Builds | Unit tests | Tested on Windows Server 2025 | Used on Windows 10 or 11 |
| --- | --- | --- | --- | --- | --- |
| App time | Yes | Yes | Yes | Yes, real windows against a stopwatch | No |
| Idle detection | Yes | Yes | Yes | Yes | No |
| Pause, single tracker, recovery after a crash | Yes | Yes | Yes | Yes | No |
| Locking | Yes | Yes | Simulated | Yes, the clock stops | No |
| Sleep and sign-out | Yes | Yes | Simulated | **No** | No |
| Video counts as active | Yes | Yes | Yes, simulated | Yes, a real video in Chrome, Edge and Firefox, playing and paused | No |
| Tray icon and menu | Yes | Yes | No | Yes, every command | No |
| Websites in Edge | Yes | Yes | Yes | Yes, the real browser and tracker | No |
| Websites in Chrome, Brave and Firefox | Yes | Yes | Yes | Yes, the real browsers and tracker | No |
| Dashboard and all pages, light and dark | Yes | Yes | Data only | Yes | No |
| Keyboard and screen reader access | Yes | Yes | Texts only | Yes, Tab on every page and Microsoft's Axe checks. Not with Narrator itself | No |
| Small windows and 175% scaling | Yes | Yes | | Yes, at 640 x 480 and at 175% | No |
| Settings, exclusions, clear history | Yes | Yes | Yes | Yes | No |
| CSV export | Yes | Yes | Yes | Yes, through the save dialog, including "Export all data" | No |
| Start at sign-in | Yes | Yes | No | Yes, except for signing in: the setting works and its command starts the tracker | No |
| Daily limits and their reminder | Yes | Yes | Yes | Yes, settings and the reminder on the screen | No |
| Installer: install, update, uninstall | Yes | Yes | | Yes, silently, and on Windows 11 | No |
| Updating from TimeTrace | Yes | Yes | Yes | Yes, and on Windows 11 | No |
| Store package | Yes | Yes | | Yes, with a certificate made for the test | No |

"Used" means a person tried it. Nobody has done that yet.

## Test results

Last full run: 137 unit tests, 10 Windows API tests, 35 desktop tests, the lock test, the installer test, 7 Chromium tests and 4 Firefox tests passed. One desktop test, the reminder on the screen, is skipped, because Windows hides notifications during the first hour of a new account. In a separate trial with the clock moved, a picture of the screen showed the reminder.

On Windows 11, 30 of 33 desktop tests passed in the last complete run. The three failures were tried again there after fixes: opening the dashboard and the video in Firefox now pass. The third, websites in Firefox, failed for another reason: Firefox was updating itself, and was recorded under a random name. That is fixed too, with a test on Windows Server 2025, but not tried again with a real Firefox update.

The Store package, version 1.0.0 with the identity from the Store, passed all its checks and Microsoft's Windows App Certification Kit. The kit still names two optional points: parts of Microsoft's own framework, and that the programs start each other, which only matters for Windows in S mode. After an update that the test forced, Windows did not start the tracker again. Opening HourBasket does.

## Bugs found and fixed

- In a window wider than about 1,400 pixels, such as a maximized one, the Dashboard and Timeline sat too far right and lost their right edge.
- An app that updates itself while it runs, such as Firefox, was recorded under the random name its old file gets.
- The lists of apps showed empty boxes in place of the icons, since websites got their letters. Pictures for the Store showed it, no test did.
- An update turned "Start with Windows" on again for someone who had turned it off in Settings.
- The dashboard sometimes did not open. The Windows App SDK's check for an open window failed with 0x8000FFFF when another copy started or closed at the same moment. HourBasket now has its own small check.
- Opened again right after closing it, the dashboard could end up with no window at all.
- A day with many sessions made the Timeline page crash.
- The memory of the tracker and the browser host grew until .NET cleaned up, by up to several megabytes. Both now clean up early.
- The published app could not start, because publishing left out its compiled interface.
- Website time stopped while the browser showed a prompt of its own, such as "Save password?".
- The window could open partly outside a small screen.
- The published app was 278 MB. Leaving out unused Windows components made it 216 MB.
- The dashboard could crash when an exported file could not be written. The fix is not covered by a test, because Windows refuses locked files before HourBasket writes.
- The extension's messages did not match what the tracker expected.
- Screen readers read out raw program data for each row in Applications and Websites, stopped at lists without a name, and did not say messages such as a wrong website address.
- The keyboard could not go back from a history. Alt+Left now does.
- The layout for small windows never took effect on the Dashboard and Reports pages, and cut off text.
- Scrolling pages were cut off above the bottom of the window.

## Known problems

- After a forced update of the Store package, tracking starts again only when HourBasket is opened or at the next sign-in. How the Store's own updates behave is not known.
- The installer is not signed, so Smart App Control blocks the app where it is on.
- The extensions are not in the browser stores. A store gives an extension a new ID, which must be added to `extensions/native-host/chromium.json`.
- Brave ignores its own native messaging registration and uses Chrome's or Chromium's. The installer sets all of them, so nothing is needed.
- While Chrome is starting, it sometimes reports a tab switch up to 2.3 seconds late, so that time goes to the previous website. This was seen once in 20 recorded switches.

## Next actions

1. Use the app for a week on a personal computer and go through [the checks by hand](TESTING.md#check-by-hand).
2. Reserve the name in the existing developer account, then follow [the steps before submitting](MSIX.md#before-submitting).
3. Publish the extensions in the browser stores, and add their IDs.

## Where things are

| Path | Contents |
| --- | --- |
| `src/` | The programs. [Architecture](ARCHITECTURE.md) describes each project |
| `extensions/` | Browser extensions and host registration |
| `installer/`, `scripts/` | Packaging |
| `tests/` | All tests and the benchmark |
| `.github/workflows/build.yml` | Builds and tests every push that changes more than documents, and drafts a release for a tag |
| `.github/workflows/package.yml` | Tests the Store package, when started by hand |
