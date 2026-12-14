using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using DataGateNetLens.App.ViewModels;

namespace DataGateNetLens.App.Views;

public partial class TrafficView : UserControl
{
    public TrafficView()
    {
        InitializeComponent();
        AddHandler(PointerPressedEvent, (_, _) => Hold(true), RoutingStrategies.Tunnel);
        // Posted, so that the click which this release completes is handled first.
        AddHandler(PointerReleasedEvent, (_, _) => Dispatcher.UIThread.Post(() => Hold(false)),
            RoutingStrategies.Tunnel, handledEventsToo: true);
        AddHandler(PointerCaptureLostEvent, (_, _) => Dispatcher.UIThread.Post(() => Hold(false)),
            RoutingStrategies.Bubble | RoutingStrategies.Direct, handledEventsToo: true);
    }

    private TrafficViewModel? _model;

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_model is not null)
            _model.ExportReady -= Save;
        _model = DataContext as TrafficViewModel;
        if (_model is not null)
            _model.ExportReady += Save;
    }

    private async void Save(string csv)
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } storage)
            return;

        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = $"netlens-{DateTime.Now:yyyy-MM-dd-HHmm}",
            DefaultExtension = "csv",
            FileTypeChoices = [new FilePickerFileType("CSV") { Patterns = ["*.csv"] }],
        });
        if (file is null)
            return;

        try
        {
            await using var stream = await file.OpenWriteAsync();
            stream.SetLength(0);
            // With a byte order mark, otherwise Excel misreads Cyrillic.
            await using var writer = new StreamWriter(stream, new System.Text.UTF8Encoding(true));
            await writer.WriteAsync(csv);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            await new Window
            {
                Title = "DataGate NetLens",
                SizeToContent = SizeToContent.WidthAndHeight,
                Content = new TextBlock { Text = e.Message, Margin = new Avalonia.Thickness(20), MaxWidth = 420, TextWrapping = Avalonia.Media.TextWrapping.Wrap },
            }.ShowDialog((Window)TopLevel.GetTopLevel(this)!);
        }
    }

    private void Hold(bool holding) => (DataContext as TrafficViewModel)?.Hold(holding);
}
