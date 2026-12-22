# Testing

GitHub Actions runs all of these for every push.

| Tests | What they use | Run them with |
| --- | --- | --- |
| `TimeTrace.UnitTests` | Session rules, time zones, database, page data and messages. Time is simulated | `dotnet test --project tests/TimeTrace.UnitTests` |
| `TimeTrace.WindowsTests` | The real Win32 API | `dotnet test --project tests/TimeTrace.WindowsTests` |
| `tests/extension` | The real extension and browser host in Chromium and Firefox, with a stand-in tracker | `npm ci`, `npx playwright install chromium`, `npm test` |
| `TimeTrace.DesktopTests` | The published programs, real windows, real Edge and the real dashboard | See below |
| `scripts/test-installer.ps1` | Install, upgrade and uninstall | Only on a test machine |
| `TimeTrace.Benchmarks` | A year of made-up data | `dotnet run -c Release --project tests/TimeTrace.Benchmarks` |

## Desktop tests

They move the mouse and open windows, so leave the computer alone while they run. They use temporary data folders. The Edge test registers the browser host for the current user.

```powershell
./scripts/publish.ps1
dotnet test --project tests/TimeTrace.DesktopTests
```

`TIMETRACE_RESULTS` can name a folder for screenshots and measurements.

## Check by hand

These need a person or hardware that the test machines do not have:

- Lock and unlock, sleep and wake, and signing out.
- The tray menu, and moving between screens with different scaling.
- Chrome, Brave and Firefox with the installed app.
- Video playing without input for longer than the idle time.
- A normal day of use, compared with what you remember.
