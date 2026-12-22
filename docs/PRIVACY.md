# Privacy

TimeTrace keeps everything on your computer. It has no account, no server, no analytics and no code that connects to the internet.

## What is recorded

| Recorded | Example |
| --- | --- |
| App name and program path | `Visual Studio Code`, `C:\...\Code.exe` |
| Website domain, if you add the extension | `github.com` |
| When each one was in front, and when you were away | 10:02 to 10:31 |
| Your settings and exclusions | Idle after 1 minute |

## What is never recorded

- What you type, or which keys you press. Windows only tells TimeTrace *when* there was input.
- Pictures of your screen, or anything inside a window.
- Window titles, page titles, full addresses, searches or form contents.
- Private or incognito windows.

## Where it is

- `%LOCALAPPDATA%\TimeTrace\timetrace.db` is a normal SQLite database that you can open, copy or delete.
- `tracker.log` and `dashboard.log`, in the same folder, contain errors only.

The database is not encrypted. Anyone who can sign in as you, or read your files, can read it.

## Your control

- **Pause** from the tray icon or Settings.
- **Exclude** any app or website in Settings. New time in it is not recorded. Existing history stays until you clear it.
- **Clear history** in Settings deletes all recorded sessions for good.
- **Export** a day's sessions or a report to CSV.
- Uninstalling asks whether to delete your history too.

## Extension permissions

| Permission | Why |
| --- | --- |
| `tabs` | Read the active tab's address. Only its domain leaves the extension |
| `nativeMessaging` | Talk to TimeTrace on this computer |
| `alarms` | Reconnect if TimeTrace was closed |
| `storage` | Remember the connection state for the popup |

It asks for no access to page contents.
