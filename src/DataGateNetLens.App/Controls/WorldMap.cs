using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using DataGateNetLens.App.Localization;

namespace DataGateNetLens.App.Controls;

/// <summary>World map shaded by the traffic exchanged with each country (Natural Earth outlines).</summary>
public sealed class WorldMap : Control
{
    // Antarctica and the far north are cut off, they would only waste height.
    private const double North = 84, South = -58;

    public static readonly StyledProperty<IReadOnlyDictionary<string, long>?> TrafficProperty =
        AvaloniaProperty.Register<WorldMap, IReadOnlyDictionary<string, long>?>(nameof(Traffic));

    private static readonly Lazy<IReadOnlyList<(string Code, Geometry Shape)>> Countries = new(Load);
    public static readonly StyledProperty<IBrush?> SeaProperty = AvaloniaProperty.Register<WorldMap, IBrush?>(nameof(Sea));
    public static readonly StyledProperty<IBrush?> LandProperty = AvaloniaProperty.Register<WorldMap, IBrush?>(nameof(Land));
    public static readonly StyledProperty<IBrush?> BorderProperty = AvaloniaProperty.Register<WorldMap, IBrush?>(nameof(Border));

    static WorldMap() => AffectsRender<WorldMap>(TrafficProperty, SeaProperty, LandProperty, BorderProperty);

    public IBrush? Sea { get => GetValue(SeaProperty); set => SetValue(SeaProperty, value); }
    public IBrush? Land { get => GetValue(LandProperty); set => SetValue(LandProperty, value); }
    public IBrush? Border { get => GetValue(BorderProperty); set => SetValue(BorderProperty, value); }

    public IReadOnlyDictionary<string, long>? Traffic
    {
        get => GetValue(TrafficProperty);
        set => SetValue(TrafficProperty, value);
    }

    // Shapes are stored in degrees, this places them into the control keeping the proportions.
    private Matrix Projection
    {
        get
        {
            var scale = Math.Min(Bounds.Width / 360, Bounds.Height / (North - South));
            return new Matrix(scale, 0, 0, scale,
                (Bounds.Width - 360 * scale) / 2 + 180 * scale,
                (Bounds.Height - (North - South) * scale) / 2 + North * scale);
        }
    }

    public override void Render(DrawingContext context)
    {
        context.FillRectangle(Sea ?? Brushes.Transparent, new Rect(Bounds.Size));
        var projection = Projection;
        if (projection.M11 <= 0)
            return;

        var max = Traffic is { Count: > 0 } t ? t.Where(p => p.Key.Length == 2).Select(p => p.Value).DefaultIfEmpty().Max() : 0;
        var border = new Pen(Border, 1 / projection.M11);

        using var clip = context.PushClip(new Rect(Bounds.Size));
        using var transform = context.PushTransform(projection);
        foreach (var (code, shape) in Countries.Value)
        {
            var bytes = Traffic?.GetValueOrDefault(code) ?? 0;
            // Logarithmic shade, otherwise one heavy country hides all the others.
            var brush = bytes > 0 && max > 0
                ? new SolidColorBrush(Color.Parse("#2F6FE4"), 0.25 + 0.75 * Math.Log(1 + bytes) / Math.Log(1 + max))
                : Land;
            context.DrawGeometry(brush, border, shape);
        }
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var projection = Projection;
        if (!projection.TryInvert(out var inverse))
            return;

        var point = e.GetPosition(this).Transform(inverse);
        var code = Countries.Value.FirstOrDefault(c => c.Shape.FillContains(point)).Code;
        var tip = code is null
            ? null
            : $"{CountryNames.Get(code)}: {Format.Bytes(Traffic?.GetValueOrDefault(code) ?? 0)}";

        if (!Equals(ToolTip.GetTip(this), tip))
            ToolTip.SetTip(this, tip);
    }

    private static IReadOnlyList<(string, Geometry)> Load()
    {
        var path = Path.Combine(AppContext.BaseDirectory, "data", "countries.geojson");
        if (!File.Exists(path))
            return [];

        using var document = JsonDocument.Parse(File.ReadAllBytes(path));
        var result = new List<(string, Geometry)>();

        foreach (var feature in document.RootElement.GetProperty("features").EnumerateArray())
        {
            var code = feature.GetProperty("properties").GetProperty("ISO_A2_EH").GetString() ?? "";
            var geometry = feature.GetProperty("geometry");
            var coordinates = geometry.GetProperty("coordinates");
            var polygons = geometry.GetProperty("type").GetString() == "Polygon"
                ? [coordinates]
                : coordinates.EnumerateArray().ToArray();

            var shape = new StreamGeometry();
            using (var figure = shape.Open())
            {
                foreach (var polygon in polygons)
                {
                    foreach (var ring in polygon.EnumerateArray())
                    {
                        var points = ring.EnumerateArray()
                            .Select(p => new Point(p[0].GetDouble(), -p[1].GetDouble()))
                            .ToList();
                        figure.BeginFigure(points[0], true);
                        foreach (var point in points.Skip(1))
                            figure.LineTo(point);
                        figure.EndFigure(true);
                    }
                }
            }

            result.Add((code, shape));
        }

        return result;
    }
}
