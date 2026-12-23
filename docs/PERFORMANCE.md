# Performance

All numbers were measured, on the dates and machines given, unless they are called an estimate.

## Programs

Measured on 23 December 2026 with the published build, on GitHub's Windows Server 2025 machine. It is a virtual machine, so an ordinary computer will differ.

The tracker is the only program that always runs. This compares it with the version from the day before, side by side for 8 minutes while the front window and website changed 96 times:

| | Before | Now |
| --- | --- | --- |
| Private memory at the start | 11.3 MB | 4.4 MB |
| Private memory after 8 minutes | 16.7 MB | 5.0 MB |
| Working set after 8 minutes | 19.8 MB | 8.1 MB |
| CPU time | 1,297 ms, 0.27% of one core | 203 ms, 0.04% of one core |
| Threads | 10 | 4 |

### Over a longer time, and with little memory

In 45 minutes and 538 changes, on 2 processors and with 1.9 GB of memory free, the tracker used 0.04% of one core. Its private memory grew from 4.5 to 8.6 MB. That was not a leak: .NET lets unused objects pile up before it cleans. Since then the tracker and the browser host clean up after each megabyte. Measured again with a change every second:

| Private memory | After 1 minute | After 4 minutes | After 12 minutes and 705 changes |
| --- | --- | --- | --- |
| Tracker | 4.8 MB | 5.3 MB | 5.3 MB |
| Browser host | 3.1 MB | 3.8 MB | 3.9 MB |

### The other programs

| | CPU | Private memory | Working set |
| --- | --- | --- | --- |
| Browser host, one for each browser | 16 ms in 8 minutes | 3.9 MB | 8.1 MB |
| Dashboard, open on Today for 10 s | 0.00% of all cores | 62 to 64 MB | 132 to 136 MB |

The dashboard showed its first chart 0.5 to 0.6 s after it was started, over three starts. On Windows 11 it used 76 MB after 30 seconds and 73 MB after 4 minutes, so it does not grow while it is open. It gives everything back when it is closed. A day with 1,500 entries opened in 0.3 s.

Working set includes memory shared with other programs. Private memory is what the program adds.

### What changed

- All three programs are compiled ahead of time, so they start without a compiler and carry less of .NET.
- The tracker and the browser host may use at most 64 MB for managed memory. Without a limit, .NET lets tens of megabytes of unused objects pile up on a computer with free memory, which looked like a leak. They also clean up after each megabyte.
- Looking up a program's path no longer takes a new 64 KB buffer each time.
- Windows is told that the tracker is not urgent, so it can use efficient cores and lower clock speeds.
- Lists build only the rows that can be seen.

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

The installer is 20 MB and the installed app 76 MB. The app was 216 MB before the programs were compiled ahead of time. Most of what is left is WinUI, which is included so that nothing else has to be installed. The Store package is 31 MB to download.

The history grows by about 225 bytes for each session. The database above has 306,315 of them in a year. At 150 to 300 sessions a day, an estimate, a year takes 12 to 25 MB.

## What keeps it light

- Windows announces window changes, so the tracker does not have to keep checking. Its timer runs every 5 s and lets Windows combine it with other wake-ups.
- The timer stops while the computer is locked or asleep, or tracking is paused.
- The dashboard loads data only while it is visible.

## Not measured yet

- Battery use, and a full day of use on a laptop.
- The tracker's memory over a whole day.
