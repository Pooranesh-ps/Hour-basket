using HourBasket.Presentation;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace HourBasket.App.Controls;

/// <summary>A bar chart of durations. It draws only when its data or size changes.</summary>
public sealed partial class BarChart : UserControl
{
    private readonly List<(Border Bar, TimeSpan Value)> _bars = [];
    private IReadOnlyList<ChartBar> _shown = [];
    private TimeSpan _maximum;
    private TimeSpan? _average;

    public BarChart() => InitializeComponent();

    /// <param name="average">A value to mark with a dashed line, or null.</param>
    public void Show(IReadOnlyList<ChartBar> bars, TimeSpan? average = null)
    {
        if (average == _average && bars.SequenceEqual(_shown))
        {
            return;
        }

        (_shown, _average) = (bars, average);
        Build(bars);
    }

    private static Style GetStyle(string name) => (Style)Application.Current.Resources[name];

    private void Build(IReadOnlyList<ChartBar> bars)
    {
        _bars.Clear();
        foreach (var grid in new[] { Lines, Axis, Plot, Labels })
        {
            grid.Children.Clear();
            grid.RowDefinitions.Clear();
            grid.ColumnDefinitions.Clear();
        }

        var longest = bars.Count == 0 ? TimeSpan.Zero : bars.Max(bar => bar.Value);
        _maximum = ChartScale.GetMaximum(longest);
        BuildScale();

        foreach (var (bar, index) in bars.Select((bar, index) => (bar, index)))
        {
            Plot.ColumnDefinitions.Add(new ColumnDefinition());
            var shape = new Border { Style = GetStyle("ChartBarStyle"), MaxWidth = 36 };
            var margin = bars.Count > 14 ? 2 : 6;

            // The whole column shows the tooltip, so short bars are easy to point at.
            var column = new Grid
            {
                Style = GetStyle("ChartColumnStyle"),
                Padding = new Thickness(margin, 0, margin, 0),
                Children = { shape },
            };
            ToolTipService.SetToolTip(column, $"{bar.Title}: {Display.Duration(bar.Value)}");
            Grid.SetColumn(column, index);
            Plot.Children.Add(column);
            _bars.Add((shape, bar.Value));
        }

        BuildLabels(bars);
        Description.Text = ChartText.Describe(bars, _average);
        AverageLine.Visibility = _average > TimeSpan.Zero ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetName(this, ChartText.Summarize(bars));
        AutomationProperties.SetFullDescription(this, ChartText.List(bars));
        SetHeights();
    }

    private void BuildScale()
    {
        for (var line = 0; line < 2; line++)
        {
            foreach (var grid in new[] { Lines, Axis })
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            }

            var rule = new Border { Style = GetStyle("ChartLineStyle") };
            Grid.SetRow(rule, line);
            Lines.Children.Add(rule);

            var label = new TextBlock
            {
                Style = GetStyle("MutedCaptionStyle"),
                Text = ChartScale.GetLabel(_maximum / (line + 1)),
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, -8, 0, 0),
            };
            Grid.SetRow(label, line);
            Axis.Children.Add(label);
        }

        var floor = new Border { Style = GetStyle("ChartLineStyle"), VerticalAlignment = VerticalAlignment.Bottom };
        Grid.SetRow(floor, 1);
        Lines.Children.Add(floor);
    }

    private void BuildLabels(IReadOnlyList<ChartBar> bars)
    {
        // A label may use the room up to the next one.
        var hasEveryLabel = bars.All(bar => bar.Label.Length > 0);
        for (var index = 0; index < bars.Count; index++)
        {
            Labels.ColumnDefinitions.Add(new ColumnDefinition());
            if (bars[index].Label.Length == 0)
            {
                continue;
            }

            var span = 1;
            while (index + span < bars.Count && bars[index + span].Label.Length == 0)
            {
                span++;
            }

            var label = new TextBlock
            {
                Style = GetStyle("MutedCaptionStyle"),
                Text = bars[index].Label,
                TextWrapping = TextWrapping.NoWrap,
                HorizontalAlignment = hasEveryLabel ? HorizontalAlignment.Center : HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Bottom,
            };
            Grid.SetColumn(label, index);
            Grid.SetColumnSpan(label, span);
            Labels.Children.Add(label);
        }
    }

    private void OnPlotSizeChanged(object sender, SizeChangedEventArgs args) => SetHeights();

    private void SetHeights()
    {
        foreach (var (bar, value) in _bars)
        {
            // Any time at all is worth a visible sliver.
            bar.Height = value > TimeSpan.Zero ? Math.Max(2, Plot.ActualHeight * (value / _maximum)) : 0;
        }

        if (_average is { } average)
        {
            AverageLine.X2 = Plot.ActualWidth;
            AverageLine.Y1 = AverageLine.Y2 = Plot.ActualHeight * (1 - (average / _maximum));
        }
    }
}
