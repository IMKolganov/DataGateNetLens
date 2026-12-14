using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DataGateNetLens.App.Localization;
using DataGateNetLens.App.Controls;
using DataGateNetLens.App.Services;
using DataGateNetLens.Core;

namespace DataGateNetLens.App.ViewModels;

public sealed record DeviceItem(
    string Dot, Geometry Icon, string Type, string Name, string System, string Ip, string Mac, string Vendor,
    string LastSeen, string FirstSeen);

public sealed partial class ScannerViewModel : ObservableObject
{
    private readonly ServiceClient _client;
    private IReadOnlyList<NetworkDevice> _devices = [];

    public ScannerViewModel(ServiceClient client) => _client = client;

    [ObservableProperty] public partial string Network { get; set; } = "";
    [ObservableProperty] public partial string ScannedAt { get; set; } = "";
    [ObservableProperty] public partial string ScanButton { get; set; } = Strings.T("Scan");
    [ObservableProperty] public partial bool CanScan { get; set; } = true;
    [ObservableProperty] public partial bool AutoScan { get; set; }
    [ObservableProperty] public partial string Search { get; set; } = "";
    [ObservableProperty] public partial IReadOnlyList<DeviceItem> Devices { get; set; } = [];

    partial void OnSearchChanged(string value) => Rebuild();

    public void Request() => _client.Send(new ClientMessage(RequestKind.Devices));

    [RelayCommand]
    private void Scan() => _client.Send(new ClientMessage(RequestKind.Scan));

    [RelayCommand]
    private void ToggleAutoScan() => _client.Send(new ClientMessage(RequestKind.SetAutoScan, Enabled: AutoScan));

    public void Apply(DeviceList list)
    {
        Network = list.Network.Length > 0 ? list.Network : Strings.T("NoNetwork");
        CanScan = !list.Scanning;
        ScanButton = Strings.T(list.Scanning ? "Scanning" : "Scan");
        AutoScan = list.AutoScan;
        ScannedAt = list.ScannedAt is { } at ? Strings.F("ScannedAt", at.ToLocalTime().ToString("d MMM, HH:mm", Strings.Culture)) : "";
        _devices = list.Devices;
        Rebuild();
    }

    private static string Vendor(NetworkDevice d) =>
        d.Vendor == OuiDatabase.RandomAddress ? Strings.T("RandomAddress") : d.Vendor;

    private void Rebuild()
    {
        var items = _devices
            .Where(d => Search.Length == 0
                || $"{Strings.Value("Device", d.Type)} {d.Name} {d.Ip} {d.Mac} {Vendor(d)}".Contains(Search, StringComparison.CurrentCultureIgnoreCase))
            .Select(d => new DeviceItem(d.Online ? "#3BB54A" : "#C5CCD1",
                d.Type switch { DeviceTypes.Router => Icons.Router, DeviceTypes.ThisComputer => Icons.Monitor, _ => Icons.Device },
                Strings.Value("Device", d.Type), d.Name, d.System, d.Ip, d.Mac, Vendor(d),
                d.LastSeen.ToLocalTime().ToString("d MMM, HH:mm", Strings.Culture),
                d.FirstSeen.ToLocalTime().ToString("d MMM, HH:mm", Strings.Culture)))
            .ToList();

        if (!Devices.SequenceEqual(items))
            Devices = items;
    }
}
