using FlaUI.Core.AutomationElements;
using FlaUI.UIA3;
using HourBasket.Database;

namespace HourBasket.DesktopTests;

/// <summary>A test with its own data folder. Everything it started is closed at the end.</summary>
public abstract class DesktopTest : IDisposable
{
    private protected readonly Installation _installation = new();
    private protected readonly UIA3Automation _automation = new();

    private protected static TimeRange Everything => new(DateTimeOffset.UnixEpoch, DateTimeOffset.UtcNow.AddDays(1));

    public void Dispose()
    {
        _automation.Dispose();
        _installation.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>Opens the first of several apps that exists, since Windows versions differ.</summary>
    private protected async Task<Window> OpenAsync(params string[] names)
    {
        foreach (var name in names)
        {
            try
            {
                var before = _automation.GetDesktop().FindAllChildren()
                    .Select(w => w.Properties.NativeWindowHandle.ValueOrDefault).ToHashSet();
                _installation.Start(name);
                return await Desktop.WaitForWindowAsync(
                    _automation,
                    w => !before.Contains(w.Properties.NativeWindowHandle.Value) && !string.IsNullOrEmpty(w.Name),
                    name);
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // Not on this version of Windows.
            }
        }

        throw new InvalidOperationException($"None of {string.Join(", ", names)} could be opened.");
    }
}
