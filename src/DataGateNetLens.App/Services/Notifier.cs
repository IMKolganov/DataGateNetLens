using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using DataGateNetLens.App.Controls;
using DataGateNetLens.App.Localization;
using DataGateNetLens.App.ViewModels;
using DataGateNetLens.App.Views;
using DataGateNetLens.Core;

namespace DataGateNetLens.App.Services;

/// <summary>One of several events listed in a popup.</summary>
public sealed record ToastLine(Geometry Badge, IBrush Color, string Text);

/// <summary>What a popup shows.</summary>
public sealed record Toast(
    string Kind,
    Geometry Badge,
    IBrush Color,
    string Subject = "",
    string Message = "",
    string Time = "",
    Bitmap? Icon = null,
    IReadOnlyList<ToastLine>? Lines = null)
{
    public bool HasIcon => Icon is not null;
    public bool HasSubject => Subject.Length > 0;
    public bool HasMessage => Message.Length > 0;
}

/// <summary>Own popups in the lower right corner, which look and work the same on Windows and Linux.</summary>
public sealed class Notifier(Action open)
{
    private const int MaxSeparate = 3, ListedInSummary = 4;

    private readonly List<ToastWindow> _visible = [];

    public void Tell(string text) => Show(new Toast("DataGate NetLens", Icons.Traffic, Brush("#2F6FE4"),
        Message: text, Time: Now()));

    public void Notify(IReadOnlyList<LogEvent> events)
    {
        if (events.Count > MaxSeparate)
        {
            var lines = events.Take(ListedInSummary).Select(e =>
            {
                var (badge, color, title) = LogViewModel.Describe(e.Kind);
                return new ToastLine(badge, Brush(color), $"{title}: {e.Subject}");
            }).ToList();
            var rest = events.Count - lines.Count;
            Show(new Toast(Strings.F("NewEvents", events.Count), Icons.Bell, Brush("#2F6FE4"),
                Message: rest > 0 ? Strings.F("More", rest) : "", Time: Now(), Lines: lines));
            return;
        }

        foreach (var e in events)
        {
            var (badge, color, title) = LogViewModel.Describe(e.Kind);
            var text = LogViewModel.Text(e);
            // Under the subject the text stands on its own line, so it starts with a capital.
            if (text.Length > 0)
                text = char.ToUpper(text[0], Strings.Culture) + text[1..];
            // For the connection itself the title already says what it is about.
            var subject = e.Kind == LogKind.InternetChanged ? "" : e.Subject;
            Show(new Toast(title, badge, Brush(color), subject, text,
                e.Time.ToLocalTime().ToString("HH:mm"), AppIcons.Get(e.Path)));
        }
    }

    private static string Now() => DateTime.Now.ToString("HH:mm");

    private static IBrush Brush(string color) => new SolidColorBrush(Avalonia.Media.Color.Parse(color));

    private void Show(Toast toast)
    {
        var window = new ToastWindow { DataContext = toast };
        window.PointerPressed += (_, _) =>
        {
            window.Close();
            open();
        };
        window.Closed += (_, _) =>
        {
            _visible.Remove(window);
            Arrange();
        };
        // The height follows the text, so the stack is laid out again once it is known.
        window.SizeChanged += (_, _) => Arrange();

        _visible.Add(window);
        window.Show();
        Arrange();
    }

    private void Arrange()
    {
        int? bottom = null;
        foreach (var window in _visible)
        {
            if (window.Screens.Primary is not { } screen)
                continue;

            var area = screen.WorkingArea;
            var width = (int)(window.Width * screen.Scaling);
            var top = (bottom ?? area.Bottom) - (int)(window.Bounds.Height * screen.Scaling);
            window.Position = new PixelPoint(area.Right - width, top);
            bottom = top;
        }
    }
}
