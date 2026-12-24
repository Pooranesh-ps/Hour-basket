<h1><img src="assets/HourBasket.png" width="40" alt="" align="top"> HourBasket</h1>

**Understand where your time goes.** HourBasket is a screen time tracker for Windows 10 and 11. It shows which apps and websites you actively use, and keeps everything on your own computer.

![The HourBasket dashboard, with today's total, a chart by hour, and the most used apps and websites](docs/screenshots/dashboard-light.png)

*Screenshots show made-up sample data.*

## Why

A useful answer to "where did today go?" needs three things: a browser and its websites must not be counted twice, time away from the computer must not count, and nobody else should see the result. HourBasket is built around those three.

## Features

- **Active time for each app**, measured from the window in front.
- **Websites inside browser time.** An hour on a website in Edge is one hour in total, never two.
- **Idle detection.** Time without input is left out after 60 seconds, or a limit you choose. Videos still count.
- **Dashboard, history, timeline and reports** for days, weeks and months, with CSV export.
- **Daily limits**, if you want them. A quiet reminder, never a block.
- **Quiet background tracking** from the tray, also after you close the window. It uses about 5 MB of memory. It can start when you sign in.
- **Your choice of what to record.** Pause, exclude apps or websites, and clear your history at any time.
- **Light and dark themes** that follow Windows.

| Timeline | Reports in dark theme |
| --- | --- |
| ![Timeline of one day](docs/screenshots/timeline-light.png) | ![Monthly report](docs/screenshots/reports-dark.png) |

| Websites in dark theme | Browser extension |
| --- | --- |
| ![Websites with time today, this week and this month](docs/screenshots/websites-dark.png) | ![The extension shows that it is tracking websites](docs/screenshots/extension.png) |

## Install

There is no release yet. A Microsoft Store version is being prepared. Until then, [build it yourself](docs/DEVELOPMENT.md#build-the-installer). It installs for you only and needs no administrator rights.

The installer is **not signed**, so Windows warns about it, and computers with Smart App Control turned on block it. [Installation](docs/INSTALLATION.md) explains this and how to add the browser extension.

## Privacy

There is no account, no server and no analytics. HourBasket records app names, program paths, website domains and times. It does not record keystrokes, screenshots, window titles or full web addresses. Read [what is recorded and where](docs/PRIVACY.md).

## How it is built

C# and .NET 10, WinUI 3, Win32, SQLite, and plain JavaScript browser extensions that connect through Native Messaging.

A small tracker runs in the background and writes to a local database. The dashboard is a separate program that reads it, so its memory is freed when you close it. See [Architecture](docs/ARCHITECTURE.md) and [Performance](docs/PERFORMANCE.md).

## Development

```powershell
dotnet build
dotnet test --project tests/HourBasket.UnitTests
```

[Development](docs/DEVELOPMENT.md) covers running, packaging and releasing. [Testing](docs/TESTING.md) covers the other tests, which run on real Windows for every push.

## Known limitations

- The installer and browser extensions are not signed or in a store. Firefox forgets the extension when it restarts.
- Windows reports only keyboard and mouse input, so reading without touching anything counts as idle after the limit.
- Whether a video is playing is known for the whole computer. A video on a second screen keeps the app in front counting for up to 3 hours.
- History is not encrypted and is not shared between computers.

What has and has not been verified is listed in [Build progress](docs/BUILD_PROGRESS.md).

## Licence

[MIT](LICENSE). Included components are listed in [Third-party notices](THIRD-PARTY-NOTICES.md). Changes are in the [changelog](CHANGELOG.md).
