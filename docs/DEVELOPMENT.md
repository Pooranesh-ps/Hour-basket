# Development

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0). Visual Studio 2026 is optional.

```
dotnet build
dotnet test
```

The solution compiles on any system, but the Windows projects only run on Windows. Elsewhere, run the portable tests:

```
dotnet test --project tests/TimeTrace.UnitTests
```

## Tests

- `TimeTrace.UnitTests` covers session rules, saving, local days and the database. Times are simulated, so nothing waits.
- `TimeTrace.WindowsTests` calls the real Win32 API.

GitHub Actions builds the solution and runs both on Windows for every push to `main`.

## Dependencies

| Package | Purpose |
| --- | --- |
| `Microsoft.Data.Sqlite` | Reads and writes the local database |
| `xunit.v3` | Runs the tests |

## Changing the database

Add a new step to the end of `Migrations.Steps`. Never edit a step that has been released.
