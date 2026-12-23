# Development

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), Python 3 for packaging the extensions, and Windows for the dashboard. Visual Studio 2026 is optional.

```powershell
dotnet build
dotnet test --project tests/HourBasket.UnitTests
```

The dashboard's XAML compiler runs only on Windows. Everything else also compiles on Linux and macOS, one project at a time.

## Run it

```powershell
./scripts/publish.ps1                 # Puts all three programs in dist\app
./scripts/register-browser-host.ps1   # Lets browsers find this build
dist\app\HourBasket.exe
```

`./scripts/register-browser-host.ps1 -Remove` undoes the second step.

Set the `HOURBASKET_DATA` environment variable to use another data folder. Each folder gets its own tracker, so a test never touches your real history.

If a XAML error appears as `WMC9999`, build with Visual Studio or its `MSBuild.exe`. The command line compiler sometimes cannot print the real message.

## Browser extensions

`extensions/shared` has the code. `extensions/chromium` and `extensions/firefox` have one manifest each.

```powershell
python scripts/build-extensions.py    # Writes dist\extensions
```

The `key` in the Chromium manifest gives the unpacked extension a fixed ID, which `extensions/native-host/chromium.json` allows. It is a public key, not a secret. A store assigns its own ID, which must be added there.

## Build the installer

Install [Inno Setup 6](https://jrsoftware.org/isinfo.php), for example with `winget install JRSoftware.InnoSetup`, then:

```powershell
./scripts/build-installer.ps1         # Writes dist\installer
```

## Build the Store package

This needs the Windows SDK, which Visual Studio includes.

```powershell
./scripts/build-msix.ps1              # Writes dist\msix
./scripts/test-msix.ps1               # Only for test machines: installs the package with a temporary certificate
```

[MSIX.md](MSIX.md) explains the package and what the Store asks for.

## Release

1. Change `Version` in `Directory.Build.props` and `version` in both extension manifests.
2. Add the changes to [CHANGELOG.md](../CHANGELOG.md).
3. Commit, then push a tag such as `v0.1.0`. GitHub Actions runs every test and attaches the installer and extension packages to a draft release.
4. Check the draft and publish it.

To sign the installer, sign the `.exe` and `.dll` files in `dist\app` that belong to HourBasket before running `build-installer.ps1 -SkipPublish`, then sign the installer itself.

## Dependencies

| Package | Purpose |
| --- | --- |
| `Microsoft.WindowsAppSDK.WinUI` | The dashboard's interface |
| `Microsoft.Data.Sqlite` | Reads and writes the local database |
| `xunit.v3` | Runs the tests |
| `FlaUI.UIA3` | Operates the dashboard in tests |
| `Axe.Windows` | Microsoft's accessibility checks, used in tests |
| `playwright` | Runs the extension in a real browser in tests |

Only the first two are part of the app. See [THIRD-PARTY-NOTICES.md](../THIRD-PARTY-NOTICES.md).

## Changing the database

Add a new step to the end of `Migrations.Steps`. Never edit a step that has been released.
