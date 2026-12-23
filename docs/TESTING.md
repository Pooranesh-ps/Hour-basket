# Testing

GitHub Actions runs all of these for every push.

| Tests | What they use | Run them with |
| --- | --- | --- |
| `TimeTrace.UnitTests` | Session rules, time zones, database, page data and messages. Time is simulated | `dotnet test --project tests/TimeTrace.UnitTests` |
| `TimeTrace.WindowsTests` | The real Win32 API | `dotnet test --project tests/TimeTrace.WindowsTests` |
| `tests/extension` | The real extension and browser host in Chromium and Firefox, with a stand-in tracker | `npm ci`, `npx playwright install chromium`, `npm test` |
| `TimeTrace.DesktopTests` | The published programs, real windows and browsers, and the real dashboard | See below |
| `scripts/test-installer.ps1` | Install, upgrade and uninstall | Only on a test machine |
| `TimeTrace.Benchmarks` | A year of made-up data | `dotnet run -c Release --project tests/TimeTrace.Benchmarks` |

## Desktop tests

They move the mouse and open windows, so leave the computer alone while they run. They use temporary data folders. The browser tests register the browser host for the current user and remove it again. Browsers that are not installed are skipped.

The lock test leaves the computer locked, so it runs only with `-explicit only`.

```powershell
./scripts/publish.ps1
dotnet test --project tests/TimeTrace.DesktopTests
```

`TIMETRACE_RESULTS` can name a folder for screenshots and measurements.

## Check by hand

These need a person or hardware that the test machines do not have:

- Unlocking, sleep and wake, signing out, and starting at sign-in.
- Moving between screens with different scaling.
- Listening to each page with Narrator, and using larger text from the Windows accessibility settings.
- A normal day of use, compared with what you remember.
