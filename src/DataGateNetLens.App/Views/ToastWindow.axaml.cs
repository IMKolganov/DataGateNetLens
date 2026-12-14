using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace DataGateNetLens.App.Views;

/// <summary>One popup. It goes away by itself, but not while the pointer is on it.</summary>
public partial class ToastWindow : Window
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(8);

    private readonly DispatcherTimer _timer = new() { Interval = Lifetime };

    public ToastWindow()
    {
        InitializeComponent();
        _timer.Tick += (_, _) => Close();
        Opened += (_, _) => _timer.Start();
        PointerEntered += (_, _) => _timer.Stop();
        PointerExited += (_, _) => _timer.Start();
        Closed += (_, _) => _timer.Stop();
    }

    private void Close_Click(object? sender, RoutedEventArgs e) => Close();
}
