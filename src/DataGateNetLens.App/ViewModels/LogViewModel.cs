using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DataGateNetLens.App.Localization;
using DataGateNetLens.App.Controls;
using DataGateNetLens.App.Services;
using DataGateNetLens.Core;

namespace DataGateNetLens.App.ViewModels;

public sealed record LogItem(
    string? Day,
    Geometry? Badge = null,
    string BadgeColor = "#5CC15C",
    Bitmap? Icon = null,
    string Subject = "",
    string Message = "",
    string Kind = "",
    string Time = "",
    bool Unread = false)
{
    public bool IsDay => Day is not null;
    public bool IsEvent => Day is null;
}

public sealed partial class LogViewModel : ObservableObject
{
    private readonly ServiceClient _client;

    public LogViewModel(ServiceClient client) => _client = client;

    public IReadOnlyList<string> Importance { get; } = [Strings.T("Important"), Strings.T("All")];
    public IReadOnlyList<string> Periods { get; } = [Strings.T("AllTime"), Strings.T("Today"), Strings.T("Last7Days")];

    [ObservableProperty] public partial int ImportanceIndex { get; set; }
    [ObservableProperty] public partial int PeriodIndex { get; set; }
    [ObservableProperty] public partial string Search { get; set; } = "";
    [ObservableProperty] public partial IReadOnlyList<LogItem> Items { get; set; } = [];

    private IReadOnlyList<LogEvent> _events = [];

    partial void OnImportanceIndexChanged(int value) => Request();
    partial void OnSearchChanged(string value) => Request();
    partial void OnPeriodIndexChanged(int value) => Rebuild();

    public void Request() => Send(RequestKind.Events);

    [RelayCommand]
    private void MarkAllRead() => Send(RequestKind.MarkAllRead);

    private void Send(RequestKind kind) =>
        _client.Send(new ClientMessage(kind, Search: Search, ImportantOnly: ImportanceIndex == 0));

    public void Apply(IReadOnlyList<LogEvent> events)
    {
        _events = events;
        Rebuild();
    }

    private void Rebuild()
    {
        var today = DateTime.Today;
        var since = PeriodIndex switch { 1 => today, 2 => today.AddDays(-6), _ => DateTime.MinValue };
        var items = new List<LogItem>();
        DateTime? day = null;

        foreach (var e in _events)
        {
            var time = e.Time.ToLocalTime().DateTime;
            if (time < since)
                continue;

            if (day != time.Date)
            {
                day = time.Date;
                items.Add(new LogItem(day == today ? Strings.T("Today")
                    : day == today.AddDays(-1) ? Strings.T("Yesterday")
                    : time.ToString("d MMMM yyyy", Strings.Culture)));
            }

            var (badge, color, kind) = Describe(e.Kind);
            items.Add(new LogItem(null, badge, color, AppIcons.Get(e.Path), e.Subject, Text(e), kind,
                time.ToString("HH:mm"), e.Important && !e.Read));
        }

        if (!Items.SequenceEqual(items))
            Items = items;
    }

    public static string Text(LogEvent e) => e.Kind switch
    {
        LogKind.FirstActivity => Strings.F("EventFirstActivity", e.Message),
        LogKind.AppChanged => Strings.F("EventAppChanged", e.Message),
        LogKind.NewDevice => Strings.F("EventNewDevice", e.Message),
        LogKind.DataLimit => Strings.F("EventDataLimit", e.Message),
        LogKind.RemoteDesktop => Strings.F("EventRemoteDesktop", e.Message),
        LogKind.DnsChanged => Strings.F("EventDns", e.Message),
        LogKind.ProxyChanged => Strings.F("EventProxy", e.Message),
        LogKind.InternetChanged => e.Message.Split(':') is ["restored", var minutes]
            ? Strings.F("EventInternetRestored", minutes)
            : Strings.T("EventInternetLost"),
        LogKind.HostsChanged => Strings.F("EventHosts", e.Message),
        LogKind.AdaptersChanged => e.Message == "added" ? Strings.T("EventAdapterAdded") : Strings.T("EventAdapterRemoved"),
        LogKind.DeviceLeft => Strings.F("EventDeviceLeft", e.Message),
        LogKind.DeviceBack => Strings.F("EventDeviceBack", e.Message),
        _ => Strings.Value("Status", e.Message),
    };

    public static (Geometry Badge, string Color, string Title) Describe(LogKind kind) => kind switch
    {
        LogKind.FirstActivity => (Icons.Star, "#5CC15C", Strings.T("FirstActivity")),
        LogKind.AppChanged => (Icons.Refresh, "#E8A23D", Strings.T("AppChanged")),
        LogKind.NewDevice => (Icons.Network, "#3D7FE8", Strings.T("NewDevice")),
        LogKind.DataLimit => (Icons.Info, "#E5484D", Strings.T("DataLimit")),
        LogKind.RemoteDesktop => (Icons.Monitor, "#E5484D", Strings.T("RemoteDesktop")),
        LogKind.DnsChanged => (Icons.Names, "#8E63CE", Strings.T("DnsChanged")),
        LogKind.ProxyChanged => (Icons.Shield, "#8E63CE", Strings.T("ProxyChanged")),
        LogKind.InternetChanged => (Icons.Globe, "#E8A23D", Strings.T("InternetAccess")),
        LogKind.HostsChanged => (Icons.Lock, "#E5484D", Strings.T("HostsChanged")),
        LogKind.AdaptersChanged => (Icons.Network, "#E8A23D", Strings.T("AdaptersChanged")),
        LogKind.DeviceLeft => (Icons.Device, "#9AA5AD", Strings.T("DeviceLeft")),
        LogKind.DeviceBack => (Icons.Device, "#3D7FE8", Strings.T("DeviceBack")),
        _ => (Icons.Info, "#9AA5AD", Strings.T("Monitoring")),
    };
}
