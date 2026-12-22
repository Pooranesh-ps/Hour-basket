using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using TimeTrace.Presentation;

namespace TimeTrace.App.Controls;

/// <summary>A bar chart of durations. It draws only when its data or size changes.</summary>
public sealed partial class BarChart : UserControl
{
    public static readonly DependencyProperty BarsProperty = DependencyProperty.Register(
        nameof(Bars), typeof(object), typeof(BarChart), new PropertyMetadata(null, OnBarsChanged));

    private readonly List<(Border Bar, TimeSpan Value)> _bars = [];
    private TimeSpan _maximum;

    public BarChart() => InitializeComponent();

    /// <summary>An <see cref="IReadOnlyList{T}"/> of <see cref="ChartBar"/>.</summary>
    public object? Bars
    {
        get => GetValue(BarsProperty);
        set => SetValue(BarsProperty, value);
    }

    private static Style GetStyle(string name) => (Style)Application.Current.Resources[name];

    private static void OnBarsChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args)
    {
        if (args.NewValue is IReadOnlyList<ChartBar> bars
            && !(args.OldValue is IReadOnlyList<ChartBar> old && old.SequenceEqual(bars)))
        {
            ((BarChart)sender).Build(bars);
        }
    }

    private void Build(IReadOnlyList<ChartBar> bars)
    {
        _bars.Clear();
        foreach (var grid in new[] { Lines, Scale, Plot, Labels })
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
        AutomationProperties.SetName(this, string.Join(
            ", ", bars.Where(bar => bar.Value > TimeSpan.Zero).Select(bar => $"{bar.Title} {Display.Duration(bar.Value)}")));
        SetHeights();
    }

    private void BuildScale()
    {
        for (var line = 0; line < 2; line++)
        {
            foreach (var grid in new[] { Lines, Scale })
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
            Scale.Children.Add(label);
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
    }
}
