# TimeTrace

Understand where your time goes. TimeTrace is a screen time tracker for Windows 10 and 11 that keeps all of its data on your computer.

> **Status: early development.** The application tracking engine works from the command line. The desktop interface, website tracking and installer are not built yet.

## What works today

- Detects the app in front and records how long you actively use it
- Stops counting when you have been idle for 60 seconds, and when the computer locks or sleeps
- Saves to a local SQLite database every 30 seconds
- Prints today's usage per app

## Try it

You need Windows and the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```
dotnet run --project src/TimeTrace.Cli -- track
```

Use your computer for a while, then press Ctrl+C and run:

```
dotnet run --project src/TimeTrace.Cli -- report
```

## Privacy

TimeTrace records app names, executable paths, and start and end times. It does not record keystrokes, window titles, screenshots or clipboard contents. It makes no network connections. Your history is stored in `%LOCALAPPDATA%\TimeTrace\timetrace.db`, and deleting that folder deletes it.

## Known limitations

- Idle detection only sees keyboard and mouse input. Watching a video for more than 60 seconds without touching either counts as idle.
- An app that is in front for less than a second can be missed.

## Roadmap

1. ~~Architecture and solution structure~~
2. Windows tracking engine: **in progress**
3. Browser extensions and website tracking
4. History, reports and statistics
5. Desktop interface
6. Performance measurements and tuning
7. Installer and first release

## Documentation

- [Architecture](docs/ARCHITECTURE.md)
- [Development](docs/DEVELOPMENT.md)
