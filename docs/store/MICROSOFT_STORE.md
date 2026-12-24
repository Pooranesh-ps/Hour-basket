# Microsoft Store: draft of the submission

Texts to copy into [Partner Center](https://partner.microsoft.com/dashboard). Nothing has been submitted. Limits come from Microsoft's pages on [listing texts](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msix/add-and-edit-store-listing-info) and [pictures](https://learn.microsoft.com/en-us/windows/uwp/publish/app-screenshots-and-images), read on 24 December 2026.

## Steps

In [Partner Center](https://partner.microsoft.com/dashboard), open HourBasket and choose **Start submission**.

1. **Pricing and availability:** all markets, base price **Free**. Under **Audience**, choose **Private audience** first and add your own email address. Only you can then install it from the Store, to try it on a real computer. Make it public in a later submission.
2. **Properties:** the category, the address of the privacy policy, and the support contact.
3. **Age ratings:** see [below](#age-rating).
4. **Packages:** upload `HourBasket-1.0.0-Store.msix`. Keep only **Windows 10/11 Desktop** ticked.
5. **Store listings, English:** the texts and [pictures](#pictures) below.
6. **Submission options:** the reason for `runFullTrust`, and the notes for the reviewers.
7. Choose **Submit for certification**.

## Choices

| Field | Answer |
| --- | --- |
| Name | HourBasket |
| Category | Productivity |
| Price | Free, no in-app purchases |
| Device family | Windows 10 and 11 desktop, x64 |
| Privacy policy | Paste the text of [privacy-policy.txt](privacy-policy.txt) into the form, instead of an address. It says the same as [PRIVACY.md](../PRIVACY.md) |
| Support contact | https://github.com/Pooranesh-ps/netpulse/issues, the same as for the owner's app NetPulse |
| Website, phone and address | Leave them empty where the form allows it. They would be public |
| Does it access, collect or send personal information? | Yes, it accesses it: which apps and websites are used. It sends nothing |

## Short description

```text
See where your computer time goes. HourBasket counts the time you spend in each app, quietly, privately and only on your own PC.
```

## Description

```text
HourBasket shows where your time on the computer really goes.

It counts the app you are using and stops when you walk away. At the end of the day you see your total, your busiest hours and the apps that took the most time.

PRIVATE BY DESIGN
Everything stays on your PC. There is no account, no server, no ads and no analytics. HourBasket never records what you type, what is on your screen or window titles.

LIGHT ON YOUR PC
The part that runs in the background needs about 5 MB of memory and hardly any processor time.

GENTLE LIMITS
Plan how long you want to spend in an app each day. HourBasket reminds you quietly. It never blocks or closes anything.

YOUR DATA IS YOURS
Export everything to CSV, leave out any app, pause whenever you like, and clear your history with one button.

Windows deletes your history when you uninstall the app. Use "Export all data" first if you want to keep it.
```

## Product features

One line for each field:

```text
Time for each app, by hour, day, week and month
Stops counting when you are away, or the PC is locked or asleep
Videos count while they play
Quiet reminders for daily limits that you set
A timeline of your day
Reports that you can export to CSV
Light and dark themes, and full keyboard use
No account and no internet connection
About 5 MB of memory in the background
```

## Later: websites

Add this to the description, with picture 4, when the extensions are in their stores:

```text
WEBSITES, IF YOU WANT THEM
Add the browser extension for Chrome, Edge, Brave or Firefox to see which websites your browser time went to. Website time is always part of your browser time, never counted twice. Full web addresses are never recorded.
```

## System requirements

| | Minimum | Recommended |
| --- | --- | --- |
| Windows | 10, version 2004 | 11 |
| Memory | 4 GB | 4 GB |
| Processor | x64 | x64 |

Windows 10 has not been tested yet.

## Search words

screen time, time tracker, app usage, digital wellbeing, productivity, usage report, focus

## Pictures

| Picture | Size | State |
| --- | --- | --- |
| At least 1 screenshot, better 4 or more, PNG | 1366 x 768 or larger | Four, 1584 x 891, taken on Windows Server 2025 with sample data: [dashboard](../screenshots/dashboard-light.png), [timeline](../screenshots/timeline-light.png), [reports](../screenshots/reports-dark.png), [websites](../screenshots/websites-dark.png) |
| App tile, PNG | 300 x 300 | [app-tile-300.png](app-tile-300.png) |
| Wide picture without text, PNG, optional | 1920 x 1080 | Not made |

Captions, at most 200 characters each:

1. Your day at a glance: total time, busiest hours and most used apps.
2. The timeline shows what you did, and when.
3. Reports for a day, week or month, ready to export.
4. Website times are a part of your browser time, never extra.

## Why it needs runFullTrust

```text
HourBasket is a desktop app that measures how long each app is in front. It uses Win32 functions for this (GetForegroundWindow, GetLastInputInfo and window events) and shows an icon in the notification area. These are not available to sandboxed apps. It does not ask for administrator rights and does not change other apps or Windows settings.
```

## Notes for the reviewers

```text
No account is needed.

1. Open HourBasket from the Start menu. It shows a short welcome.
2. Use any other app for a minute, then open HourBasket again. The app appears under "Applications".
3. Closing the window leaves tracking on. The icon next to the clock opens the window, pauses tracking or quits.
4. "Start with Windows" is off until the user turns it on.

A small program, HourBasket.Tracker.exe, does the counting in the background. It listens on 127.0.0.1 (port 47821, 47822 or 47823), so that our optional browser extension can tell it the domain of the open tab. Nothing outside the PC can connect, and web pages are refused. The app makes no connections to the internet.
```

## Age rating

The questionnaire decides the rating. For every question about violence, sexual content, language, drugs, gambling, purchases, contact between users, sharing of location or personal information with others, and open internet access, the answer is no.

## The package

The workflow "Store package" builds and tests it, then keeps it in a draft release that only the owner sees. It is not signed, because the Store signs it. A new version needs a higher number in `Directory.Build.props`. The Store refuses versions that start with 0.
