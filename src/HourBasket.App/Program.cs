using HourBasket.Core;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;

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
        WinRT.ComWrappersSupport.InitializeComWrappers();

        // A second launch brings the open window to the front instead of opening another.
        var instance = AppInstance.FindOrRegisterForKey(Paths.PipeName);
        if (!instance.IsCurrent)
        {
            // Waiting must not block this thread, because the redirect needs its messages handled.
            var activation = AppInstance.GetCurrent().GetActivatedEventArgs();
            Task.Run(() => instance.RedirectActivationToAsync(activation).AsTask()).Wait();
            return;
        }

        Application.Start(parameters =>
        {
            SynchronizationContext.SetSynchronizationContext(
                new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));
            _ = new App();
        });
    }
}
