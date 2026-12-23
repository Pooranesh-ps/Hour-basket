using HourBasket.App.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace HourBasket.App.Controls;

/// <summary>An app's icon, or the first letter of a website. Fetching website icons would need the internet.</summary>
public sealed partial class AppIcon : UserControl
{
    public static readonly DependencyProperty PathProperty = DependencyProperty.Register(
        nameof(Path), typeof(string), typeof(AppIcon), new PropertyMetadata(null, OnChanged));

    public static readonly DependencyProperty DomainProperty = DependencyProperty.Register(
        nameof(Domain), typeof(string), typeof(AppIcon), new PropertyMetadata(null, OnChanged));

    public AppIcon() => InitializeComponent();

    public string? Path
    {
        get => (string?)GetValue(PathProperty);
        set => SetValue(PathProperty, value);
    }

    /// <summary>The website, or null for an app.</summary>
    public string? Domain
    {
        get => (string?)GetValue(DomainProperty);
        set => SetValue(DomainProperty, value);
    }

    private static async void OnChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args) =>
        await ((AppIcon)sender).LoadAsync();

    // XAML hands over a missing text as an empty one.
    private bool IsWebsite => !string.IsNullOrEmpty(Domain);

    private string? IconPath => IsWebsite || string.IsNullOrEmpty(Path) ? null : Path;

    private async Task LoadAsync()
    {
        Tile.Visibility = IsWebsite ? Visibility.Visible : Visibility.Collapsed;
        Letter.Text = Domain is [var first, ..] ? char.ToUpperInvariant(first).ToString() : "";
        var path = IconPath;
        var icon = path is null ? null : await IconCache.GetAsync(path);

        // Lists reuse rows, so this one may show another app by now.
        if (path == IconPath)
        {
            Picture.Source = icon;
            Fallback.Visibility = icon is null && !IsWebsite ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
