using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace DataGateNetLens.App.Controls;

public static class Palette
{
    public static readonly Color Download = Color.Parse("#FFCB1F");
    public static readonly Color Upload = Color.Parse("#FF7A2F");
    public static readonly IBrush DownloadBrush = new SolidColorBrush(Download);
    public static readonly IBrush UploadBrush = new SolidColorBrush(Color.Parse("#F59AC8"));
}

/// <summary>Thin line under a list row: its length is the share of the largest row.</summary>
public sealed class SplitBar : Control
{
    public static readonly StyledProperty<double> DownProperty = AvaloniaProperty.Register<SplitBar, double>(nameof(Down));
    public static readonly StyledProperty<double> UpProperty = AvaloniaProperty.Register<SplitBar, double>(nameof(Up));

    static SplitBar() => AffectsRender<SplitBar>(DownProperty, UpProperty);

    public double Down { get => GetValue(DownProperty); set => SetValue(DownProperty, value); }
    public double Up { get => GetValue(UpProperty); set => SetValue(UpProperty, value); }

    public override void Render(DrawingContext context)
    {
        var down = Bounds.Width * Math.Clamp(Down, 0, 1);
        var up = Bounds.Width * Math.Clamp(Up, 0, 1 - Math.Clamp(Down, 0, 1));
        context.FillRectangle(Palette.DownloadBrush, new Rect(0, 0, down, Bounds.Height));
        context.FillRectangle(Palette.UploadBrush, new Rect(down, 0, up, Bounds.Height));
    }
}

/// <summary>Half circle split between download and upload.</summary>
public sealed class ArcGauge : Control
{
    public static readonly StyledProperty<double> DownShareProperty =
        AvaloniaProperty.Register<ArcGauge, double>(nameof(DownShare), 1);

    static ArcGauge() => AffectsRender<ArcGauge>(DownShareProperty);

    public double DownShare { get => GetValue(DownShareProperty); set => SetValue(DownShareProperty, value); }

    public override void Render(DrawingContext context)
    {
        var radius = Math.Min(Bounds.Width / 2, Bounds.Height) - 4;
        if (radius <= 0)
            return;

        var center = new Point(Bounds.Width / 2, Bounds.Height - 2);
        // Without any traffic there is nothing to split.
        if (double.IsNaN(DownShare))
        {
            Arc(context, center, radius, 180, 359.9, new SolidColorBrush(Colors.Gray, 0.35));
            return;
        }

        var split = 180 + 180 * Math.Clamp(DownShare, 0, 1);
        Arc(context, center, radius, 180, split, Palette.DownloadBrush);
        Arc(context, center, radius, split, 360, Palette.UploadBrush);
    }

    private static void Arc(DrawingContext context, Point center, double radius, double from, double to, IBrush brush)
    {
        if (to - from < 0.5)
            return;

        Point At(double degrees) => new(
            center.X + radius * Math.Cos(degrees * Math.PI / 180),
            center.Y + radius * Math.Sin(degrees * Math.PI / 180));

        var geometry = new StreamGeometry();
        using (var path = geometry.Open())
        {
            path.BeginFigure(At(from), false);
            path.ArcTo(At(to), new Size(radius, radius), 0, false, SweepDirection.Clockwise);
            path.EndFigure(false);
        }

        context.DrawGeometry(null, new Pen(brush, 6), geometry);
    }
}
