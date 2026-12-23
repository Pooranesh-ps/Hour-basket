using HourBasket.App.Services;
using HourBasket.Core;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace HourBasket.App;

public static class Program
{
    private static readonly AppPaths Paths = AppPaths.ForCurrentUser();

    public static Log Log { get; } = new(Paths.DashboardLogPath);

    [STAThread]
    private static void Main()
    {
        try
        {
            Run();
        }
        catch (Exception exception)
        {
            Log.Error("The dashboard could not start.", exception);
            throw;
        }
    }

    private static void Run()
    {
        // A second launch brings the open window to the front instead of opening another.
        using var single = SingleWindow.OpenOrCall(Paths);
        if (single is null)
        {
            return;
        }

        WinRT.ComWrappersSupport.InitializeComWrappers();
        Application.Start(parameters =>
        {
            SynchronizationContext.SetSynchronizationContext(
                new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            _ = new App(single);
        });
    }
}
