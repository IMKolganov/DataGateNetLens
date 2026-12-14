using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DataGateNetLens.App.Localization;
using DataGateNetLens.App.Services;
using DataGateNetLens.Core;

namespace DataGateNetLens.App.ViewModels;

public sealed partial class MainViewModel : ObservableObject
{
    public const string TrafficPage = "traffic", AppsPage = "apps", LogPage = "log",
        ScannerPage = "scanner", HardwarePage = "hardware", SettingsPage = "settings";

    private int _ticks;
    private bool _connected;

    private readonly ServiceClient _client;

    /// <param name="previous">The view model being replaced after a language change.</param>
    public MainViewModel(ServiceClient client, UserSettings user, MainViewModel? previous = null)
    {
        Settings = new SettingsViewModel(client, user);
        Settings.LanguageChanged += () => LanguageChanged?.Invoke();
        _client = client;
        Traffic = new TrafficViewModel(client);
        Log = new LogViewModel(client);
        Scanner = new ScannerViewModel(client);
        Hardware = previous?.Hardware ?? new HardwareViewModel();
        if (previous is not null)
        {
            Traffic.CopyFrom(previous.Traffic);
            Page = previous.Page;
        }

        client.Received += Apply;
        client.Disconnected += OnDisconnected;
    }

    public void Detach()
    {
        _client.Received -= Apply;
        _client.Disconnected -= OnDisconnected;
    }

    private void OnDisconnected()
    {
        _connected = false;
        Status = Strings.T("ServiceDown");
        Settings.Disconnected();
        var installed = ServiceControl.IsInstalled();
        Banner = Strings.T(installed || !OperatingSystem.IsWindows() ? "ServiceDown" : "ServiceMissing");
        CanStartService = installed;
    }

    public SettingsViewModel Settings { get; }

    /// <summary>What stands between the user and real data, empty when nothing does.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBanner))]
    public partial string Banner { get; set; } = "";

    public bool HasBanner => Banner.Length > 0;

    [ObservableProperty] public partial bool CanStartService { get; set; }

    [RelayCommand]
    private void StartService() => ServiceControl.Start();

    public TrafficViewModel Traffic { get; }
    public AppsViewModel Apps { get; } = new();
    public LogViewModel Log { get; }
    public ScannerViewModel Scanner { get; }
    public HardwareViewModel Hardware { get; }

    public event Action<IReadOnlyList<LogEvent>>? ImportantEvents;
    public event Action<LiveState>? LiveReceived;

    public string Credits { get; } = $"IP Geolocation by DB-IP (db-ip.com) · {Strings.T("MapCredit")}";

    public event Action? LanguageChanged;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsTraffic), nameof(IsApps), nameof(IsLog), nameof(IsScanner), nameof(IsHardware), nameof(IsSettings))]
    public partial string Page { get; set; } = TrafficPage;

    [ObservableProperty] public partial string Status { get; set; } = Strings.T("Connecting");

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasUnread), nameof(UnreadText))]
    public partial int Unread { get; set; }

    public bool IsTraffic => Page == TrafficPage;
    public bool IsApps => Page == AppsPage;
    public bool IsLog => Page == LogPage;
    public bool IsScanner => Page == ScannerPage;
    public bool IsHardware => Page == HardwarePage;
    public bool IsSettings => Page == SettingsPage;
    public bool HasUnread => Unread > 0;
    public string UnreadText => Unread > 9 ? "9+" : Unread.ToString();

    [RelayCommand]
    public void Show(string page)
    {
        Page = page;
        if (page == LogPage)
            Log.Request();
        if (page == ScannerPage)
            Scanner.Request();
        if (page == TrafficPage)
            Traffic.Request();
        if (page == SettingsPage)
            Settings.Request();
    }

    private void Apply(ServerMessage message)
    {
        if (message.Live is { } live)
            Apply(live);
        if (message.Report is { } report)
            Traffic.Apply(report);
        if (message.Moment is { } moment)
            Traffic.ApplyMoment(moment);
        if (message.Events is { } events)
        {
            Log.Apply(events);
            Unread = events.Count(e => e.Important && !e.Read);
        }

        if (message.Devices is { } devices)
            Scanner.Apply(devices);
        if (message.Export is { } export)
            Traffic.Apply(export);
        if (message.Settings is { } settings)
            Settings.Apply(settings);
    }

    private void Apply(LiveState live)
    {
        Status = Strings.Value("Status", live.Status);
        Banner = live.Status switch
        {
            MonitorStatus.Monitoring => "",
            MonitorStatus.Demo => Strings.T("DemoBanner"),
            _ => Status,
        };
        CanStartService = false;
        Unread = live.UnreadCount;
        LiveReceived?.Invoke(live);
        Traffic.Apply(live);
        Apps.Apply(live);
        if (live.Resources is { } resources)
            Hardware.Apply(resources);

        // Lists of the visible page are refreshed while it is open.
        var reconnected = !_connected;
        _connected = true;
        if (reconnected)
            Show(Page);
        if (IsLog && live.NewEvents.Count > 0)
            Log.Request();
        if (IsScanner && ++_ticks % 2 == 0)
            Scanner.Request();

        var important = live.NewEvents.Where(e => e.Important).ToList();
        if (important.Count > 0)
            ImportantEvents?.Invoke(important);
    }
}
