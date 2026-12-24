# HourBasket privacy policy

Last changed on 24 December 2026.

HourBasket is a Windows app that shows how you spend your time on the computer. It keeps everything on your computer. It has no account, no online server, no analytics and no code that connects to the internet. Nothing is sent to the developer or to anyone else.

## What is recorded

| Recorded | Example |
| --- | --- |
| App name and program path | `Visual Studio Code`, `C:\...\Code.exe` |
| Website domain, if you add the extension and allow it there | `github.com` |
| When each one was in front, and when you were away | 10:02 to 10:31 |
| Your settings, exclusions and daily limits | Idle after 1 minute |

## What is never recorded

- What you type, or which keys you press. Windows only tells HourBasket *when* there was input.
- Pictures of your screen, or anything inside a window.
- Window titles, page titles, full addresses, searches or form contents.
- Private or incognito windows.

## Where it is

- `%LOCALAPPDATA%\HourBasket\hourbasket.db` is a normal SQLite database that you can open, copy or delete.
- The version from the Microsoft Store keeps it in `%LOCALAPPDATA%\Packages\...\LocalState` instead, and Windows deletes it when you uninstall that version. Use **Export all data** first if you want to keep it.
- If a file is damaged, or before a new version changes its format, a copy is kept in the same folder. **Clear history** deletes those copies too.
- `tracker.log` and `dashboard.log`, in the same folder, contain errors only.

The database is not encrypted. Anyone who can sign in as you, or read your files, can read it.

## Your control

- **Websites** are only recorded after you allow it on the page the extension opens. The HourBasket button in the browser turns it off again.
- **Pause** from the tray icon or Settings.
- **Exclude** any app or website in Settings. New time in it is not recorded. Existing history stays until you clear it.
- **Clear history** in Settings deletes all recorded sessions for good.
- **Export** everything, or a day, week or month, to CSV.
- **Uninstalling** the version from the Microsoft Store deletes your history. The other installer asks first.

## Extension permissions

| Permission | Why |
| --- | --- |
| `tabs` | Read the active tab's address. Only its domain leaves the extension |
| `nativeMessaging` | Talk to HourBasket on this computer |
| `http://127.0.0.1/*` | The same, for the version from the Microsoft Store. This address always means your own computer |
| `alarms` | Reconnect if HourBasket was closed |
| `storage` | Remember whether you allowed website tracking in the extension |

It asks for no access to page contents or to any website.

## Questions

Open an issue at https://github.com/Pooranesh-ps/netpulse/issues and mention HourBasket. That page is shared with NetPulse, another app by the same developer. Issues are public, so leave out anything personal.
