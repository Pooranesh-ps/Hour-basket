# Performance

All numbers were measured, on the dates and machines given. Nothing here is an estimate.

## Programs

Measured on 23 December 2026 with the published build, on GitHub's Windows Server 2025 machine. It is a virtual machine, so an ordinary computer will differ.

| | CPU, share of all cores | Private memory | Working set |
| --- | --- | --- | --- |
| Tracker, 30 s with a window in use | 0.00% to 0.08% over ten runs | 9 to 10 MB | 38 to 39 MB |
| Dashboard, 10 s open on Today | 0.00% | 65 to 67 MB | 159 to 161 MB |

Windows counts CPU time in steps of about 16 ms, so 0.00% means less than one step.

The dashboard showed its first chart 0.7 to 1.3 s after it was started, over three starts. Only the tracker stays in memory after the dashboard is closed.

Working set includes memory shared with other programs. Private memory is what the program adds.

## Accuracy

The desktop tests switch between real windows and compare the saved time with a stopwatch. In every run so far, the difference for each app was under 0.1 s in visits of 4 to 10 s.

## Database

`HourBasket.Benchmarks` fills a database with 365 busy days: 306,315 app and website sessions, far more than most people would create. Measured on a Linux virtual machine on 23 December 2026:

| Query | First time | Median after that |
| --- | --- | --- |
| Dashboard | 13 ms | under 1 ms |
| Applications | 24 ms | 7 ms |
| Websites | 94 ms | 78 ms |
| Timeline, one day | 7 ms | 2 ms |
| One app's history | 15 ms | 11 ms |
| Report, one month | 60 ms | 46 ms |
| Saving, as the tracker does every 30 s | | 0.07 ms |

The database was 69 MB.

## Size

The installer is 53 MB and the installed app is 216 MB. Most of it is .NET and WinUI, which are included so that nothing else has to be installed.

## What keeps it light

- Windows announces window changes, so the tracker does not have to keep checking. Its timer runs every 5 s and lets Windows combine it with other wake-ups.
- The timer stops while the computer is locked or asleep, or tracking is paused.
- The dashboard loads data only while it is visible.

## Not measured yet

- Battery use, and a full day of use on a laptop.
- Long-term memory growth of the tracker.
