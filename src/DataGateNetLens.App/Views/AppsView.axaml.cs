using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using DataGateNetLens.App.Services;
using DataGateNetLens.App.ViewModels;

namespace DataGateNetLens.App.Views;

public partial class AppsView : UserControl
{
    public AppsView() => InitializeComponent();

    private static AppRowViewModel? Row(object? sender) => (sender as Control)?.DataContext as AppRowViewModel;

    private void OpenFolder_Click(object? sender, RoutedEventArgs e)
    {
        if (Row(sender)?.Path is { } path)
            Shell.Reveal(path);
    }

    private void CopyPath_Click(object? sender, RoutedEventArgs e) => Copy(Row(sender)?.Path);

    private void CopyHosts_Click(object? sender, RoutedEventArgs e) => Copy(Row(sender)?.AllHosts);

    private async void Copy(string? text)
    {
        if (text is not null && TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
            await clipboard.SetTextAsync(text);
    }
}
