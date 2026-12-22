using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using TimeTrace.App.Services;

namespace TimeTrace.App.Controls;

/// <summary>An app's icon, or a globe for a website.</summary>
public sealed partial class AppIcon : UserControl
{
    public static readonly DependencyProperty PathProperty = DependencyProperty.Register(
        nameof(Path), typeof(string), typeof(AppIcon), new PropertyMetadata(null, OnChanged));

    public static readonly DependencyProperty IsWebsiteProperty = DependencyProperty.Register(
        nameof(IsWebsite), typeof(bool), typeof(AppIcon), new PropertyMetadata(false, OnChanged));

    private const string AppGlyph = "\uECAA";
    private const string WebsiteGlyph = "\uE774";

    public AppIcon() => InitializeComponent();

    public string? Path
    {
        get => (string?)GetValue(PathProperty);
        set => SetValue(PathProperty, value);
    }

    public bool IsWebsite
    {
        get => (bool)GetValue(IsWebsiteProperty);
        set => SetValue(IsWebsiteProperty, value);
    }

    private static async void OnChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args) =>
        await ((AppIcon)sender).LoadAsync();

    private async Task LoadAsync()
    {
        var path = IsWebsite ? null : Path;
        Fallback.Glyph = IsWebsite ? WebsiteGlyph : AppGlyph;
        var icon = path is null ? null : await IconCache.GetAsync(path);

        // Lists reuse rows, so this one may show another app by now.
        if (path == (IsWebsite ? null : Path))
        {
            Picture.Source = icon;
            Fallback.Visibility = icon is null ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
