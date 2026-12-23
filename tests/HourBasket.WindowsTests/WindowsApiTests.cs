using System.Diagnostics;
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

    /// <summary>What Firefox does when it updates itself while it is open.</summary>
    [Fact]
    public void An_app_that_was_renamed_while_it_runs_keeps_its_name()
    {
        var folder = Directory.CreateTempSubdirectory("HourBasket-").FullName;
        var started = Path.Combine(folder, "browser.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "PING.EXE"), started);
        using var process = Process.Start(new ProcessStartInfo(started, "-n 60 127.0.0.1") { CreateNoWindow = true })!;
        try
        {
            var away = Directory.CreateDirectory(Path.Combine(folder, "tobedeleted")).FullName;
            File.Move(started, Path.Combine(away, "moz2c9d3e9b-064b-47d9-aa24-aed6105727bc"));

            var app = ProcessResolver.Resolve((uint)process.Id);

            Assert.Equal("browser", app?.ProcessName);
            Assert.EndsWith(@"\browser.exe", app?.ExecutablePath);
            Assert.DoesNotContain("tobedeleted", app?.ExecutablePath);
        }
        finally
        {
            process.Kill();
            process.WaitForExit();
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData(@"C:\Apps\app.exe", null, @"C:\Apps\app.exe")]
    [InlineData(@"C:\Apps\App.exe", @"\Device\HarddiskVolume3\apps\app.EXE", @"C:\Apps\App.exe")]
    [InlineData(@"C:\Apps\Long name.exe", @"\Device\HarddiskVolume3\Apps\LONGNA~1.EXE", @"C:\Apps\Long name.exe")]
    [InlineData(@"\\server\apps\new.exe", @"\Device\Mup\server\apps\app.exe", @"\\server\apps\new.exe")]
    [InlineData(@"D:\Firefox\tobedeleted\moz1", @"\Device\HarddiskVolume12\Firefox\firefox.exe", @"D:\Firefox\firefox.exe")]
    public void Only_a_renamed_file_gets_its_first_path_back(string now, string? startedAs, string expected) =>
        Assert.Equal(expected, ProcessResolver.GetPathBeforeRename(now, startedAs));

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
