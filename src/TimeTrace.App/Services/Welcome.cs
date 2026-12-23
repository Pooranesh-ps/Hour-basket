using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace TimeTrace.App.Services;

/// <summary>Explains, once, what is recorded and what is left to choose.</summary>
public static class Welcome
{
    /// <summary>Shows it if this is a new history that has not been introduced yet.</summary>
    /// <returns>Whether the user wants to set up website tracking now.</returns>
    public static async Task<bool> ShowIfNewAsync(AppSession session, FrameworkElement root)
    {
        if (session.Settings.IsIntroduced
            || await session.QueryAsync((database, _) => database.GetKnownApps().Count > 0))
        {
            return false;
        }

        var startsNow = await StartupSetting.IsEnabledAsync();
        var startup = new CheckBox { Content = "Start with Windows", IsChecked = startsNow };
        var content = new StackPanel { Spacing = 16, MaxWidth = 440 };
        content.Children.Add(Describe(
            "What is recorded",
            "Which app is in front, and for how long. It stays on this computer. TimeTrace never records what you type, what is on your screen or full web addresses."));
        content.Children.Add(Describe(
            "Websites are optional",
            "Without the browser extension, a browser counts as one app. With it, you also see which websites the time went to."));
        content.Children.Add(Describe(
            "It works in the background",
            "You can close this window. The icon next to the clock opens it again, and can pause or quit tracking."));
        content.Children.Add(startup);

        var dialog = new ContentDialog
        {
            XamlRoot = root.XamlRoot,
            RequestedTheme = root.ActualTheme,
            Title = "Welcome to TimeTrace",
            Content = new ScrollViewer { Content = content },
            PrimaryButtonText = "Done",
            SecondaryButtonText = "Set up websites",
            DefaultButton = ContentDialogButton.Primary,
        };
        var result = await dialog.ShowAsync();
        if (startup.IsChecked is { } starts && starts != startsNow)
        {
            await StartupSetting.SetEnabledAsync(starts);
        }

        await session.SaveSettingsAsync(settings => settings with { IsIntroduced = true });
        return result == ContentDialogResult.Secondary;
    }

    private static StackPanel Describe(string title, string text)
    {
        var panel = new StackPanel { Spacing = 2 };
        panel.Children.Add(new TextBlock { Text = title, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        panel.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap });
        return panel;
    }
}
