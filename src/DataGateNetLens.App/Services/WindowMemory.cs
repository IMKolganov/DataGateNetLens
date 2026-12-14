using Avalonia;
using Avalonia.Controls;

namespace DataGateNetLens.App.Services;

/// <summary>The window comes back where and how big it was left.</summary>
public static class WindowMemory
{
    public static void Restore(Window window, UserSettings user)
    {
        if (user.Window is not { } saved)
            return;

        window.Width = Math.Max(window.MinWidth, saved.Width);
        window.Height = Math.Max(window.MinHeight, saved.Height);

        // A monitor that is no longer there must not leave the window out of reach.
        var corner = new PixelPoint(saved.X, saved.Y);
        if (window.Screens.All.Any(s => s.WorkingArea.Contains(corner + new PixelPoint(100, 20))))
        {
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            window.Position = corner;
        }

        if (saved.Maximized)
            window.WindowState = WindowState.Maximized;
    }

    public static void Remember(Window window, UserSettings user)
    {
        // A hidden or minimized window reports places that are not worth keeping.
        if (!window.IsVisible || window.WindowState == WindowState.Minimized)
            return;

        var maximized = window.WindowState == WindowState.Maximized;
        // A maximized window remembers the size it will return to.
        user.Window = maximized && user.Window is { } before
            ? before with { Maximized = true }
            : new WindowPlacement(window.Position.X, window.Position.Y, window.Width, window.Height, maximized);
        user.Save();
    }
}
