using System.Collections.ObjectModel;
using Microsoft.UI.Xaml.Controls;
using TimeTrace.App.Services;
using TimeTrace.Presentation;

namespace TimeTrace.App.Controls;

/// <summary>App sessions in order. Websites are indented under their browser, as part of its time.</summary>
public sealed partial class TimelineList : UserControl
{
    private readonly ObservableCollection<TimelineRow> _rows = [];

    public TimelineList()
    {
        InitializeComponent();
        Rows.ItemsSource = _rows;
    }

    public void Show(IReadOnlyList<TimelineRow> rows) => _rows.UpdateTo(rows);
}
