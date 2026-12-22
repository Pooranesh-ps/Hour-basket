using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using TimeTrace.Core;

namespace TimeTrace.App;

public static class Program
{
    [STAThread]
    private static void Main()
    {
        WinRT.ComWrappersSupport.InitializeComWrappers();

        // A second launch brings the open window to the front instead of opening another.
        var instance = AppInstance.FindOrRegisterForKey(AppPaths.ForCurrentUser().PipeName);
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
