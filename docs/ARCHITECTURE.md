# Architecture

## Projects

| Project | Job | Runs on |
| --- | --- | --- |
| `TimeTrace.Core` | Session rules, the tracking loop, and the interfaces the other projects implement | Any system |
| `TimeTrace.Tracking` | Reads the foreground app and idle time through Win32 | Windows |
| `TimeTrace.Database` | SQLite storage, migrations and usage queries | Any system |
| `TimeTrace.Cli` | Command line app for running the engine before the interface exists | Windows |

Planned: `TimeTrace.App` (WinUI 3 interface), `TimeTrace.BrowserBridge` (Native Messaging host) and `extensions/` (browser extensions).

`TimeTrace.Core` depends on nothing else, so the rules that decide what counts can be tested without Windows, a database or real waiting.

## How time is counted

Once a second, `TrackingService` takes a sample: the time, the app in front, and the time since the last input. `SessionTracker` turns samples into sessions:

- **Same app:** the running session is extended to the time of the sample.
- **Different app:** the running session ends and the next one starts at the same moment, so sessions never overlap.
- **Idle:** once the idle threshold is reached, the session is cut back to the last input. The idle minute itself is not counted.
- **No foreground app, or the lock screen:** the session ends.
- **More than 10 seconds between samples:** the computer was asleep, so the session ends at the last sample before the gap.
- **Clock moved back by under 5 minutes:** samples are ignored until the clock catches up, which prevents overlaps. A bigger change is treated as deliberate, and tracking carries on from the new time.

## Storage

Sessions are kept in memory and saved every 30 seconds in one transaction, including the one still running. A crash loses at most the last 30 seconds.

Times are stored in UTC as milliseconds. Sessions are not split at midnight. Queries cut each session to the range they ask for, so a session over midnight is shared between both days, and days with a clock change are 23 or 25 hours long. This replaces a stored session date, which would become wrong if the user changed time zone.

The schema version is held in SQLite's `user_version`, and `Migrations` applies any missing steps when the database opens.

## Decisions

- **Sampling instead of window events.** One check a second is simple and also covers idle time. Windows can report foreground changes as events, but that needs a message loop, which arrives with the desktop interface. Resource use will be measured before choosing.
- **`Microsoft.Data.Sqlite` instead of Entity Framework Core.** There are few queries, and the plain library starts faster and uses less memory.
- **Apps are identified by process name.** Microsoft Store apps change folder with every update, so paths would split their history.

## Limits of the platform

- Windows reports keyboard and mouse input only, so watching a video looks the same as being away.
- Store apps can run inside a shared host process, `ApplicationFrameHost`. TimeTrace looks inside the window for the real app.
- Windows can hide the path of protected processes. They are recorded by process name.
- Browser extensions can only see their own browser. The desktop app will decide whether that browser is in front before counting website time.
- Firefox needs its own extension package and Native Messaging manifest, because both formats differ from Chromium's.
