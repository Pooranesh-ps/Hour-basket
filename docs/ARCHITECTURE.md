# Architecture

HourBasket is three small programs that share one folder and one local database.

```mermaid
flowchart LR
    W[Windows: front window, input, lock, sleep] --> T
    E[Browser extension] -- Native Messaging --> H[HourBasket.BrowserHost.exe]
    H -- named pipe --> T[HourBasket.Tracker.exe<br>tray icon, always running]
    T -- writes sessions --> D[(hourbasket.db)]
    D -- reads --> A[HourBasket.exe<br>dashboard, open when needed]
    A -- "settings changed" over named pipe --> T
```

The tracker is separate from the dashboard so that only a small process stays in memory. Closing the dashboard frees everything the interface uses, and tracking carries on.

## Projects

| Project | Job | Runs on |
| --- | --- | --- |
| `HourBasket.Core` | Session rules, the tracking loop, website rules, and the messages between programs | Any system |
| `HourBasket.Database` | SQLite storage, migrations, settings and usage queries | Any system |
| `HourBasket.Presentation` | What each page shows, periods, chart scales and CSV export | Any system |
| `HourBasket.BrowserBridge` | `HourBasket.BrowserHost.exe`, started by the browser | Any system |
| `HourBasket.Tracking` | Reads the front window, idle time and video playback through Win32 | Windows |
| `HourBasket.Tracker` | `HourBasket.Tracker.exe`: tray icon, power and lock events, the pipe server | Windows |
| `HourBasket.App` | `HourBasket.exe`: the WinUI 3 dashboard | Windows |
| `extensions/` | Browser extensions with shared source for Chromium and Firefox | Browsers |

The rules that decide what counts are in projects that do not touch Windows, so they are tested without a desktop, a real clock or waiting.

## How time is counted

Windows tells the tracker when the front window changes. A timer also runs every 5 seconds while someone is active, every second while they are idle, and not at all while the computer is locked or asleep, or tracking is paused. Each event produces a sample: the time, the app in front, the website if it is a browser, and the time since the last input. `SessionTracker` turns samples into sessions:

- **Same app:** the running session is extended.
- **Different app:** the running session ends and the next starts at the same moment, so sessions never overlap.
- **Idle:** once the idle threshold is reached, the session is cut back to the last input, and an idle session starts there.
- **Video:** an app that keeps the screen on, as video players do, counts as active for up to 3 hours without input. This can be turned off in Settings.
- **Lock screen, desktop or no app:** the session ends.
- **More than 15 seconds between samples:** the computer was asleep, so the session ends at the last sample.
- **Clock moved back by under 5 minutes:** samples are ignored until the clock catches up, which prevents overlaps. A bigger change is treated as deliberate.

### Websites are part of browser time

A website session belongs to a usage session of its browser and can never be longer than it. Totals add up usage sessions only, so an hour on a website is one hour, not two.

The extension reports the active tab's domain. The tracker checks the browser behind each connection from its process, and counts a website only while that browser is in front.

### Daily limits

A limit belongs to an app, or to a website and everything under it. After each save, the tracker compares the time used today with the limit of whatever is in front. It mentions a limit once 3 minutes before and once when it is reached, through a silent Windows notification, and never blocks anything. It waits while something fills the whole screen. There is no extra timer.

## Storage

Sessions are kept in memory and saved every 30 seconds in one transaction, including the one still running. A crash loses at most the last 30 seconds. A damaged database is moved aside and a new one started, so tracking continues and nothing is deleted.

Times are stored in UTC as milliseconds. Sessions are not split at midnight. Queries cut each session to the range they ask for, so a session over midnight is shared between both days, and days with a clock change are 23 or 25 hours long.

The schema version is held in SQLite's `user_version`, and `Migrations` applies any missing steps when the database opens, after making a copy.

The app was called TimeTrace at first. `EarlierHistory` moves a history from that time to the new folder, before the database is opened. A Store package copies the history of an installed version. Write-ahead logging lets the dashboard read while the tracker writes.

## Security

- The named pipe accepts only the current Windows user and is not reachable over the network.
- Messages are small JSON objects with a fixed set of types and a size limit. The extension can report a domain and ask for the connection status. Nothing it sends is ever run as a command or used as a path.
- The version from the Microsoft Store lets the extension connect through `127.0.0.1` instead. It accepts only the extension, and only from browsers of the same user. [Details](MSIX.md#browsers).
- The browser itself decides which extension may start the host, from the ID in `extensions/native-host`.
- Everything runs without administrator rights.

See [PRIVACY.md](PRIVACY.md) for what is recorded.

## Decisions

- **Window events with a slow timer, instead of checking every second.** Switches are recorded at the moment they happen, with far fewer wake-ups.
- **`Microsoft.Data.Sqlite` instead of Entity Framework Core.** There are few queries, and the plain library starts faster and uses less memory.
- **Apps are identified by process name.** Microsoft Store apps change folder with every update, so paths would split their history.
- **A small bar chart control instead of a chart library.** HourBasket needs one kind of chart. A library would add a second graphics engine to the installer.
- **An Inno Setup installer and an MSIX package.** The package is for the Microsoft Store, which signs it for free. Browsers cannot find the browser host of a package, so there the extension connects to the tracker directly. [The assessment](MSIX.md) compares the ways to do this.
- **Compiled ahead of time.** The tracker always runs, so its memory matters most. The price is that Windows objects have to be asked for their type with `As<T>()`, and lists handed to the interface must be created in the `HourBasket.App` project.
- **The extension asks before it reports anything.** The browser stores require consent for browsing data, and a tracker should ask anyway.
- **Two extension packages.** Chromium browsers and Firefox need different manifests. The code is shared.

## Limits of the platform

- Windows reports only that there was keyboard or mouse input. Reading on paper next to the computer looks the same as being away.
- Whether a video is playing is known for the whole computer, not for each app.
- Microsoft Store apps can run inside a shared host process, `ApplicationFrameHost`. HourBasket looks inside the window for the real app.
- Windows can hide the path of protected processes. They are recorded by process name.
- Extensions cannot see private windows unless allowed, and HourBasket ignores them even then.
