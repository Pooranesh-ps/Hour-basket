using System.Collections.ObjectModel;
using HourBasket.App.Services;
using HourBasket.Presentation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace HourBasket.App.Controls;

/// <summary>Apps or websites with their time and share.</summary>
public sealed partial class UsageList : UserControl
{
    private readonly ObservableCollection<UsageRow> _rows = [];

    public UsageList()
    {
        InitializeComponent();
        Rows.ItemsSource = _rows;
    }

    /// <summary>What to say when there is nothing to list.</summary>
    public string EmptyMessage { get; set; } = "";

    public void Show(IReadOnlyList<UsageRow> rows)
    {
        _rows.UpdateTo(rows);
        EmptyText.Text = EmptyMessage;
        EmptyText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }
}
