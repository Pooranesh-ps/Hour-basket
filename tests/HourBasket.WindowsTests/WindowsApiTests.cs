using HourBasket.Tracking;

namespace HourBasket.WindowsTests;

/// <summary>Calls the real Win32 API, so these only run on Windows.</summary>
public class WindowsApiTests
{
    [Fact]
    public void Resolves_a_running_process_to_its_executable()
    {
        var app = ProcessResolver.Resolve((uint)Environment.ProcessId);

        Assert.NotNull(app);
        Assert.Equal(Environment.ProcessPath, app.ExecutablePath, ignoreCase: true);
        Assert.Equal(Path.GetFileNameWithoutExtension(Environment.ProcessPath), app.ProcessName, ignoreCase: true);
        Assert.NotEmpty(app.DisplayName);
    }

    [Fact]
    public void A_process_that_does_not_exist_resolves_to_nothing()
    {
        // Windows process ids are multiples of four.
        Assert.Null(ProcessResolver.Resolve(uint.MaxValue / 2 - 2));
    }

    [Fact]
    public void Reads_idle_time_within_the_time_since_startup()
    {
        var idle = new WindowsActivitySource().GetTimeSinceLastInput();

        Assert.InRange(idle, TimeSpan.Zero, TimeSpan.FromMilliseconds(uint.MaxValue));
    }

    [Fact]
    public void Reading_the_foreground_app_is_stable()
    {
        var source = new WindowsActivitySource();

        Assert.Equal(source.GetForegroundApp(), source.GetForegroundApp());
    }
}
