using System.Globalization;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace DataGateNetLens.App.Controls;

public sealed record ChartSeries(IReadOnlyList<double> Values, Color Color);

/// <param name="Capacity">How many values fill the whole width; shorter series stick to the right.</param>
public sealed record ChartData(
    IReadOnlyList<ChartSeries> Series,
    double Max,
    int Capacity,
    string MaxLabel = "",
    DateTimeOffset? From = null,
    DateTimeOffset? To = null,
    int? Marker = null);

/// <summary>Filled smooth area chart with optional scale and time labels.</summary>
public sealed class AreaChart : Control
{
    private const double LabelHeight = 20;
    private const double HeaderHeight = 22;

    public static readonly StyledProperty<ChartData?> DataProperty =
        AvaloniaProperty.Register<AreaChart, ChartData?>(nameof(Data));

    public static readonly StyledProperty<IBrush?> FillProperty = AvaloniaProperty.Register<AreaChart, IBrush?>(nameof(Fill));
    public static readonly StyledProperty<IBrush?> LabelBrushProperty = AvaloniaProperty.Register<AreaChart, IBrush?>(nameof(LabelBrush));
    public static readonly StyledProperty<IBrush?> GridBrushProperty = AvaloniaProperty.Register<AreaChart, IBrush?>(nameof(GridBrush));

    static AreaChart() => AffectsRender<AreaChart>(DataProperty, FillProperty, LabelBrushProperty, GridBrushProperty);

    public static readonly StyledProperty<ICommand?> PickCommandProperty =
        AvaloniaProperty.Register<AreaChart, ICommand?>(nameof(PickCommand));

    /// <summary>Receives the index of the clicked value.</summary>
    public ICommand? PickCommand
    {
        get => GetValue(PickCommandProperty);
        set => SetValue(PickCommandProperty, value);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (PickCommand is not { } command || Data is not { Series.Count: > 0 } data
            || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;

        var count = data.Series[0].Values.Count;
        if (count < 2)
            return;

        var step = Bounds.Width / Math.Max(1, data.Capacity - 1);
        var index = (int)Math.Round((e.GetPosition(this).X - (Bounds.Width - step * (count - 1))) / step);
        index = Math.Clamp(index, 0, count - 1);

        // People aim at a peak and miss it by a few pixels, so the highest value nearby wins.
        var reach = (int)(8 / step);
        index = Enumerable.Range(Math.Max(0, index - reach), Math.Min(count - 1, index + reach) - Math.Max(0, index - reach) + 1)
            .OrderByDescending(i => data.Series.Max(s => s.Values[i]))
            .ThenBy(i => Math.Abs(i - index))
            .First();

        if (command.CanExecute(index))
            command.Execute(index);
    }

    public IBrush? Fill { get => GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public IBrush? LabelBrush { get => GetValue(LabelBrushProperty); set => SetValue(LabelBrushProperty, value); }
    public IBrush? GridBrush { get => GetValue(GridBrushProperty); set => SetValue(GridBrushProperty, value); }

    public ChartData? Data
    {
        get => GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    public override void Render(DrawingContext context)
    {
        var size = Bounds.Size;
        context.FillRectangle(Fill ?? Brushes.Transparent, new Rect(size));
        if (Data is not { } data || size.Width < 10 || size.Height < 10)
            return;

        var top = data.MaxLabel.Length > 0 ? HeaderHeight : 0;
        var bottom = size.Height - (data.From is null ? 0 : LabelHeight);

        foreach (var series in data.Series)
            DrawSeries(context, series, data, size.Width, top, bottom);

        if (data.MaxLabel.Length > 0)
        {
            var label = Text(data.MaxLabel);
            context.DrawText(label, new Point(8, 3));
            context.DrawLine(new Pen(GridBrush, 1), new Point(16 + label.Width, top), new Point(size.Width - 8, top));
        }

        if (data is { Marker: { } marker, Series.Count: > 0 })
        {
            var step = size.Width / Math.Max(1, data.Capacity - 1);
            var x = size.Width - step * (data.Series[0].Values.Count - 1 - marker);
            context.DrawLine(new Pen(LabelBrush, 1, DashStyle.Dash), new Point(x, top), new Point(x, bottom));
        }

        if (data is { From: { } from, To: { } to })
            DrawTimes(context, from.ToLocalTime(), to.ToLocalTime(), size.Width, bottom);
    }

    private static void DrawSeries(DrawingContext context, ChartSeries series, ChartData data,
        double width, double top, double bottom)
    {
        var values = series.Values;
        if (values.Count < 2 || data.Max <= 0)
            return;

        var step = width / Math.Max(1, data.Capacity - 1);
        var start = width - step * (values.Count - 1);
        Point At(int i) => new(start + step * i,
            bottom - (bottom - top) * Math.Clamp(values[i] / data.Max, 0, 1));

        var fill = new StreamGeometry();
        var line = new StreamGeometry();
        using (var area = fill.Open())
        using (var edge = line.Open())
        {
            area.BeginFigure(new Point(start, bottom), true);
            area.LineTo(At(0));
            edge.BeginFigure(At(0), false);

            // Control points at the middle with the same heights never overshoot below the baseline.
            for (var i = 1; i < values.Count; i++)
            {
                var (a, b) = (At(i - 1), At(i));
                var middle = (a.X + b.X) / 2;
                area.CubicBezierTo(new Point(middle, a.Y), new Point(middle, b.Y), b);
                edge.CubicBezierTo(new Point(middle, a.Y), new Point(middle, b.Y), b);
            }

            area.LineTo(new Point(width, bottom));
            area.EndFigure(true);
            edge.EndFigure(false);
        }

        context.DrawGeometry(new SolidColorBrush(series.Color, 0.75), null, fill);
        context.DrawGeometry(null, new Pen(new SolidColorBrush(series.Color), 1), line);
    }

    private void DrawTimes(DrawingContext context, DateTimeOffset from, DateTimeOffset to,
        double width, double y)
    {
        var span = to - from;
        var format = span.TotalMinutes <= 10 ? "HH:mm:ss" : span.TotalDays <= 1.1 ? "HH:mm" : "dd.MM";
        var count = Math.Max(2, (int)(width / 130));

        for (var i = 0; i < count; i++)
        {
            var text = Text((from + span * ((i + 0.5) / count)).ToString(format, CultureInfo.CurrentCulture));
            context.DrawText(text, new Point(width * (i + 0.5) / count - text.Width / 2, y + 2));
        }
    }

    private FormattedText Text(string text) =>
        new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface.Default, 11, LabelBrush);
}
