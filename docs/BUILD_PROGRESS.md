# Build progress

Updated 24 December 2026.

**Current phase:** HourBasket 0.1.0 (called TimeTrace until 24 December) is built and tested on GitHub's Windows machines, as an installer and as a Microsoft Store package. What remains needs a personal computer, the owner's Store account, or the browser stores. [Release readiness](RELEASE_READINESS.md) has the details.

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
| Daily limits and their reminder | Yes | Yes | Yes | Settings yes. The reminder itself has not been seen: the test machines show no notification of this kind from any program tried | No |
| Installer: install, update, uninstall | Yes | Yes | | Yes, silently, and on Windows 11 | No |
| Updating from TimeTrace | Yes | Yes | Yes | Yes, and on Windows 11 | No |
| Store package | Yes | Yes | | Yes, with a certificate made for the test | No |

"Used" means a person tried it. Nobody has done that yet.

## Test results

Last full run: 106 unit tests, 4 Windows API tests, 31 desktop tests, the lock test, the installer test, 6 Chromium tests and 3 Firefox tests, all passing.

## Bugs found and fixed

- The dashboard sometimes did not open. The Windows App SDK's check for an open window failed with 0x8000FFFF when another copy started or closed at the same moment. HourBasket now has its own small check.
- Opened again right after closing it, the dashboard could end up with no window at all.
- A day with many sessions made the Timeline page crash.
- The tracker's memory grew steadily, and it woke up more often than needed.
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

- The installer is not signed, so Smart App Control blocks the app where it is on.
- The extensions are not in the browser stores. A store gives an extension a new ID, which must be added to `extensions/native-host/chromium.json`.
- Brave ignores its own native messaging registration and uses Chrome's or Chromium's. The installer sets all of them, so nothing is needed.
- Once in 20 recorded tab switches on the test machines, Chrome's new website started counting 2.3 seconds late, so that time went to the previous website. The other 19 were within 0.1 seconds. Chrome was still starting for the first time; the cause is not confirmed.

## Next actions

1. Use the app for a week on a personal computer and go through [the checks by hand](TESTING.md#check-by-hand).
2. Open the developer account and reserve the name, then follow [the steps before submitting](MSIX.md#before-submitting).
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
