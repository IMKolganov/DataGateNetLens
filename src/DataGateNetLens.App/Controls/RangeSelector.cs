using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace DataGateNetLens.App.Controls;

/// <summary>A part of the timeline, both ends as fractions of its width.</summary>
public sealed record Selection(double Start, double End);

/// <summary>An event on the timeline.</summary>
/// <param name="Position">Fraction of the width.</param>
public sealed record TimelineDot(double Position, string Color, string Text);

/// <summary>
/// Two handles over the timeline. Drag a handle to move one end, drag between them to move the whole
/// selection, drag elsewhere to make a new one, double click to select everything again.
/// </summary>
public sealed class RangeSelector : Control
{
    private const double Grab = 10, Handle = 7;

    private enum Drag { None, Start, End, Move }

    public static readonly StyledProperty<double> StartProperty =
        AvaloniaProperty.Register<RangeSelector, double>(nameof(Start));

    public static readonly StyledProperty<double> EndProperty =
        AvaloniaProperty.Register<RangeSelector, double>(nameof(End), 1);

    public static readonly StyledProperty<ICommand?> CommandProperty =
        AvaloniaProperty.Register<RangeSelector, ICommand?>(nameof(Command));

    public static readonly StyledProperty<IBrush?> ShadeProperty =
        AvaloniaProperty.Register<RangeSelector, IBrush?>(nameof(Shade));

    public static readonly StyledProperty<IBrush?> AccentProperty =
        AvaloniaProperty.Register<RangeSelector, IBrush?>(nameof(Accent));

    public static readonly StyledProperty<IReadOnlyList<TimelineDot>?> DotsProperty =
        AvaloniaProperty.Register<RangeSelector, IReadOnlyList<TimelineDot>?>(nameof(Dots));

    public IReadOnlyList<TimelineDot>? Dots { get => GetValue(DotsProperty); set => SetValue(DotsProperty, value); }

    private Drag _drag;
    private double _start, _end, _anchor;

    static RangeSelector() =>
        AffectsRender<RangeSelector>(StartProperty, EndProperty, ShadeProperty, AccentProperty, DotsProperty);

    public RangeSelector() => Cursor = new Cursor(StandardCursorType.SizeWestEast);

    public double Start { get => GetValue(StartProperty); set => SetValue(StartProperty, value); }
    public double End { get => GetValue(EndProperty); set => SetValue(EndProperty, value); }
    public ICommand? Command { get => GetValue(CommandProperty); set => SetValue(CommandProperty, value); }
    public IBrush? Shade { get => GetValue(ShadeProperty); set => SetValue(ShadeProperty, value); }
    public IBrush? Accent { get => GetValue(AccentProperty); set => SetValue(AccentProperty, value); }

    // While dragging, new reports must not move the handles from under the pointer.
    private (double Start, double End) Shown => _drag == Drag.None ? (Start, End) : (_start, _end);

    public override void Render(DrawingContext context)
    {
        var (width, height) = (Bounds.Width, Bounds.Height);
        // Without a drawn background the control would not receive the pointer.
        context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));

        var (start, end) = Shown;
        var (left, right) = (start * width, end * width);
        context.FillRectangle(Shade ?? Brushes.Transparent, new Rect(0, 0, left, height));
        context.FillRectangle(Shade ?? Brushes.Transparent, new Rect(right, 0, Math.Max(0, width - right), height));

        foreach (var dot in Dots ?? [])
            context.DrawEllipse(new SolidColorBrush(Color.Parse(dot.Color)), null, new Point(dot.Position * width, 5), 3.5, 3.5);

        var pen = new Pen(Accent, 1.5);
        foreach (var x in new[] { left, right })
        {
            // Kept inside the control, otherwise the outer handles would be cut in half.
            var inside = Math.Clamp(x, Handle, Math.Max(Handle, width - Handle));
            context.DrawLine(pen, new Point(x, 0), new Point(x, height));
            context.DrawEllipse(Brushes.White, pen, new Point(inside, height / 2), Handle, Handle);
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || Bounds.Width <= 0)
            return;

        if (e.ClickCount == 2)
        {
            Command?.Execute(new Selection(0, 1));
            return;
        }

        var x = e.GetPosition(this).X;
        (_start, _end) = (Start, End);
        var (left, right) = (_start * Bounds.Width, _end * Bounds.Width);
        var whole = _start <= 0 && _end >= 1;
        _anchor = At(x);

        if (Math.Abs(x - left) <= Grab + Handle && Math.Abs(x - left) <= Math.Abs(x - right))
            _drag = Drag.Start;
        else if (Math.Abs(x - right) <= Grab + Handle)
            _drag = Drag.End;
        else if (!whole && x > left && x < right)
            _drag = Drag.Move;
        else
        {
            (_start, _end) = (_anchor, _anchor);
            _drag = Drag.End;
        }

        e.Pointer.Capture(this);
        InvalidateVisual();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_drag == Drag.None)
        {
            // The marks are too small for controls of their own, so the tip follows the pointer.
            var x = e.GetPosition(this).X;
            var near = (Dots ?? []).Where(d => Math.Abs(d.Position * Bounds.Width - x) <= 5).Take(5).ToList();
            ToolTip.SetTip(this, near.Count == 0 ? null : string.Join('\n', near.Select(d => d.Text)));
            return;
        }

        var at = At(e.GetPosition(this).X);
        if (_drag == Drag.Move)
        {
            var shift = Math.Clamp(at - _anchor, -_start, 1 - _end);
            (_start, _end, _anchor) = (_start + shift, _end + shift, _anchor + shift);
        }
        else
        {
            if (_drag == Drag.Start)
                _start = at;
            else
                _end = at;

            // A handle pulled across the other one takes its role.
            if (_start > _end)
            {
                (_start, _end) = (_end, _start);
                _drag = _drag == Drag.Start ? Drag.End : Drag.Start;
            }
        }

        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_drag == Drag.None)
            return;

        var selection = new Selection(_start, _end);
        e.Pointer.Capture(null);
        _drag = Drag.None;
        Command?.Execute(selection);
        InvalidateVisual();
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        _drag = Drag.None;
        InvalidateVisual();
    }

    private double At(double x) => Math.Clamp(x / Bounds.Width, 0, 1);
}
