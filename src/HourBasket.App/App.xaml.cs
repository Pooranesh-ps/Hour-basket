using System.Globalization;
using HourBasket.App.Services;
using HourBasket.Core;
using Microsoft.UI.Xaml;

namespace HourBasket.App;

public partial class App : Application
{
    private readonly SingleWindow _single;
    private MainWindow? _window;

    internal App(SingleWindow single)
    {
        _single = single;
        UnhandledException += (_, args) => Program.Log.Error("The dashboard had to close.", args.Exception);
        InitializeComponent();
        Session = new AppSession(AppPaths.ForCurrentUser());
    }

    public static new App Current => (App)Application.Current;

    public AppSession Session { get; }

    public MainWindow Window => _window ?? throw new InvalidOperationException("The window is not open yet.");

    protected override async void OnLaunched(LaunchActivatedEventArgs args)
    {
        // The tracker creates or repairs the database, so it goes first.
        try
        {
            await Session.StartAsync();
        }
        catch (Exception exception)
        {
            // Without this the program would close without a word.
            Program.Log.Error("The history could not be opened.", exception);
            StartProblem.Show(Session.Paths, exception);
            Session.Dispose();
            Exit();
            return;
        }

        _window = new MainWindow();

        // Closing takes a moment. Opened again in that time, the app would only call this window and quit.
        // The database stays open until the process ends, because a page can still be reading from it.
        _window.Closed += (_, _) => _single.Dispose();
        var queue = _window.DispatcherQueue;
        _single.OnCalled(() => queue.TryEnqueue(_window.BringToFront));
        _window.Activate();
    }

    public static string Version =>
        typeof(App).Assembly.GetName().Version?.ToString(3) ?? 0.ToString(CultureInfo.InvariantCulture);
}
