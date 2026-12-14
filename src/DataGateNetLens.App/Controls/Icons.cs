using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;

namespace DataGateNetLens.App.Controls;

/// <summary>Own line icons on a 24×24 grid.</summary>
public static class Icons
{
    public static Geometry Traffic { get; } = Parse("M3,19 L8,8 L12,15 L16,4 L21,19 Z");
    public static Geometry Apps { get; } = Parse("M4,4 H10 V10 H4 Z M14,4 H20 V10 H14 Z M4,14 H10 V20 H4 Z M14,14 H20 V20 H14 Z");
    public static Geometry Bell { get; } = Parse("M6,17 V11 C6,7 8.5,4.5 12,4.5 C15.500,4.5 18,7 18,11 V17 Z M4,17 H20 M10,20 H14 M12,2.5 V4.5");
    public static Geometry Network { get; } = Parse("M9,3 H15 V9 H9 Z M3,15 H9 V21 H3 Z M15,15 H21 V21 H15 Z M12,9 V12 M6,15 V12 H18 V15");
    public static Geometry Chip { get; } = Parse("M7,7 H17 V17 H7 Z M10,10 H14 V14 H10 Z M9,3 V7 M15,3 V7 M9,17 V21 M15,17 V21 M3,9 H7 M3,15 H7 M17,9 H21 M17,15 H21");

    public static Geometry Graph { get; } = Parse("M3,15 C6,15 6,7 9,7 C12,7 12,18 15,18 C18,18 17,12 21,12");
    public static Geometry Columns { get; } = Parse("M3,5 H21 V19 H3 Z M9,5 V19 M15,5 V19");
    public static Geometry Globe { get; } = Parse("M12,3 A9,9 0 1 1 11.99,3 Z M3,12 H21 M12,3 C8,7 8,17 12,21 C16,17 16,7 12,3");
    public static Geometry Search { get; } = Parse("M10.5,4 A6.5,6.5 0 1 1 10.49,4 Z M15.5,15.5 L21,21");

    public static Geometry Lock { get; } = Parse("M5,11 H19 V20 H5 Z M8,11 V8 C8,2.7 16,2.7 16,8 V11");
    public static Geometry Shield { get; } = Parse("M12,3 L20,6 V12 C20,17 16,20 12,21.500 C8,20 4,17 4,12 V6 Z");
    public static Geometry Database { get; } = Parse("M5,6 C5,2.500 19,2.500 19,6 C19,9.500 5,9.500 5,6 V18 C5,21.500 19,21.500 19,18 V6 M5,12 C5,15.500 19,15.500 19,12");
    public static Geometry Mail { get; } = Parse("M3,6 H21 V18 H3 Z M3,6 L12,13 L21,6");
    public static Geometry Monitor { get; } = Parse("M3,4 H21 V16 H3 Z M9,20 H15 M12,16 V20");
    public static Geometry Printer { get; } = Parse("M7,9 V3 H17 V9 M7,17 H3 V9 H21 V17 H17 M7,14 H17 V21 H7 Z");
    public static Geometry Clock { get; } = Parse("M12,3 A9,9 0 1 1 11.99,3 Z M12,7 V12 L16,14");
    public static Geometry Names { get; } = Parse("M5,4 H19 V20 H5 Z M8,8 H16 M8,12 H16 M8,16 H13");
    public static Geometry Dots { get; } = Parse("M5,11 A1,1 0 1 1 4.99,11 Z M12,11 A1,1 0 1 1 11.99,11 Z M19,11 A1,1 0 1 1 18.99,11 Z");

    public static Geometry Router { get; } = Parse("M3,14 H21 V20 H3 Z M7,17 H7.1 M11,17 H11.1 M17,14 V9 M13.500,7 C15.500,5 18.500,5 20.500,7");
    public static Geometry Device { get; } = Parse("M7,3 H17 V21 H7 Z M11,18 H13");

    public static Geometry Star { get; } = Parse("M12,3 L14.5,9 L21,9.500 L16,13.800 L17.600,20 L12,16.600 L6.400,20 L8,13.800 L3,9.500 L9.500,9 Z");
    public static Geometry Refresh { get; } = Parse("M19,9 C16,2 6,4 5,11 M19,3 V9 H13 M5,15 C8,22 18,20 19,13 M5,21 V15 H11");
    public static Geometry Info { get; } = Parse("M12,3 A9,9 0 1 1 11.99,3 Z M12,11 V17 M12,7 V7.5");
    public static Geometry Gear { get; } = Parse("M10.5,3 H13.5 L14,5.6 L16.2,6.5 L18.4,5 L20.5,7.1 L19,9.3 L19.9,11 L21,11 V13.5 L18.9,14 L18,16.2 L19.5,18.4 L17.4,20.5 L15.2,19 L13.5,19.6 L13.5,21 H10.5 L10,18.9 L7.8,18 L5.6,19.5 L3.5,17.4 L5,15.2 L4.4,13.5 L3,13.5 V10.5 L5.1,10 L6,7.8 L4.5,5.6 L6.6,3.5 L8.8,5 L10.5,4.4 Z M12,8.5 A3.5,3.5 0 1 1 11.99,8.5 Z");
    public static Geometry Window { get; } = Parse("M3,5 H21 V19 H3 Z M3,9 H21");

    private static Geometry Parse(string data) => Geometry.Parse(data);
}

/// <summary>Draws one of the icons in the inherited text colour.</summary>
public sealed class Glyph : Control
{
    public static readonly StyledProperty<Geometry?> DataProperty = AvaloniaProperty.Register<Glyph, Geometry?>(nameof(Data));

    public static readonly StyledProperty<IBrush?> ForegroundProperty = TextElement.ForegroundProperty.AddOwner<Glyph>();

    static Glyph() => AffectsRender<Glyph>(DataProperty, ForegroundProperty);

    public Geometry? Data { get => GetValue(DataProperty); set => SetValue(DataProperty, value); }
    public IBrush? Foreground { get => GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }

    public override void Render(DrawingContext context)
    {
        var scale = Math.Min(Bounds.Width, Bounds.Height) / 24;
        if (Data is null || scale <= 0)
            return;

        using var transform = context.PushTransform(Matrix.CreateScale(scale, scale));
        // The pen is scaled with the picture, so its width is divided back to stay thin at any size.
        context.DrawGeometry(null,
            new Pen(Foreground, 1.4 / scale, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), Data);
    }
}
