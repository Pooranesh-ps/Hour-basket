using System.Collections.ObjectModel;
using HourBasket.App.Services;
using HourBasket.Presentation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace HourBasket.App.Controls;

/// <summary>App sessions in order. Websites are indented under their browser, as part of its time.</summary>
public sealed partial class TimelineList : UserControl
{
    private readonly ObservableCollection<TimelineLine> _lines = [];

    public TimelineList()
    {
        InitializeComponent();
        Rows.ItemsSource = _lines;
    }

    public void Show(IReadOnlyList<TimelineRow> rows) => _lines.UpdateTo(TimelineLine.From(rows));
}

public sealed partial class TimelineTemplates : DataTemplateSelector
{
    public DataTemplate? App { get; set; }

    public DataTemplate? Website { get; set; }

    /// <summary>The bar runs from an app to the last of its websites, with a gap before the next app.</summary>
    public static Thickness GetBarMargin(bool isLast, double top) => new(0, top, 0, isLast ? 8 : 0);

    protected override DataTemplate? SelectTemplateCore(object item) =>
        item is TimelineLine { Site: not null } ? Website : App;

    protected override DataTemplate? SelectTemplateCore(object item, DependencyObject container) =>
        SelectTemplateCore(item);
}
