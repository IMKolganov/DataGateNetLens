using DataGateNetLens.Core;
using DataGateNetLens.Platform.Windows;
using Xunit;

namespace DataGateNetLens.Tests;

public sealed class AlertTests : IDisposable
{
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"netlens-alerts-{Guid.NewGuid():N}.db");
    private readonly NetLensStore _store;
    private readonly DateTimeOffset _now = DateTimeOffset.Now;

    public AlertTests() => _store = new NetLensStore(_path);

    public void Dispose()
    {
        _store.Dispose();
        File.Delete(_path);
    }

    private static SystemState State(string dns = "1.1.1.1", string proxy = "", bool? internet = true,
        string hosts = "h1", string[]? adapters = null, params RemoteSession[] remote) => new(
        new Dictionary<string, string> { ["Ethernet"] = dns }, new Dictionary<string, string> { ["user"] = proxy },
        internet, "hosts-file", hosts, adapters ?? ["Card"], remote);

    // Every value needs two equal readings, so each state is shown to the watcher twice.
    private List<LogEvent> Twice(SystemWatcher watcher, SystemState state, int minute = 0) =>
        [.. watcher.Check(_now.AddMinutes(minute), state), .. watcher.Check(_now.AddMinutes(minute), state)];

    [Fact]
    public void Changed_settings_are_reported_once_and_the_first_look_is_silent()
    {
        var watcher = new SystemWatcher(_store);
        Assert.Empty(Twice(watcher, State()));

        var changed = State(dns: "9.9.9.9", proxy: "host:8080", hosts: "h2", adapters: ["Card", "VPN"]);
        var events = Twice(watcher, changed);

        Assert.Equal([LogKind.DnsChanged, LogKind.ProxyChanged, LogKind.HostsChanged, LogKind.AdaptersChanged],
            events.Select(e => e.Kind));
        Assert.Equal("1.1.1.1 → 9.9.9.9", events[0].Message);
        Assert.Equal("— → host:8080", events[1].Message);
        Assert.Equal(("VPN", "added"), (events[3].Subject, events[3].Message));
        Assert.Empty(Twice(watcher, changed));
    }

    [Fact]
    public void A_change_made_while_the_service_was_off_is_noticed()
    {
        Twice(new SystemWatcher(_store), State());

        var events = Twice(new SystemWatcher(_store), State(dns: "9.9.9.9"));

        Assert.Equal(LogKind.DnsChanged, Assert.Single(events).Kind);
    }

    [Fact]
    public void A_single_odd_reading_and_an_empty_dns_list_mean_nothing()
    {
        var watcher = new SystemWatcher(_store);
        Twice(watcher, State());

        Assert.Empty(watcher.Check(_now, State(dns: "9.9.9.9", internet: false)));
        Assert.Empty(Twice(watcher, State()));
        Assert.Empty(Twice(watcher, State(dns: "")));
    }

    [Fact]
    public void Lost_internet_is_reported_with_the_time_it_was_away()
    {
        var watcher = new SystemWatcher(_store);
        // Not there right after a start is no event.
        Assert.Empty(Twice(watcher, State(internet: false)));
        Assert.Empty(Twice(watcher, State()));

        Assert.Equal("lost", Assert.Single(Twice(watcher, State(internet: false), 1)).Message);
        Assert.Equal("restored:4", Assert.Single(Twice(watcher, State(), 5)).Message);
    }

    [Fact]
    public void No_outage_is_reported_for_the_network_coming_back_after_sleep()
    {
        var watcher = new SystemWatcher(_store);
        Twice(watcher, State());

        watcher.Resumed();

        Assert.Empty(Twice(watcher, State(internet: false), 60));
        Assert.Empty(Twice(watcher, State(), 61));
    }

    [Fact]
    public void A_remote_desktop_session_is_reported_when_it_appears_and_when_it_returns()
    {
        var watcher = new SystemWatcher(_store);
        var session = new RemoteSession(2, "laptop", "ivan");

        var first = Assert.Single(watcher.Check(_now, State(remote: session)));
        Assert.Equal((LogKind.RemoteDesktop, "laptop", "ivan"), (first.Kind, first.Subject, first.Message));
        Assert.Empty(watcher.Check(_now, State(remote: session)));
        Assert.Empty(watcher.Check(_now, State()));
        Assert.Single(watcher.Check(_now, State(remote: session)));
    }

    [Fact]
    public void A_device_leaves_after_two_scans_without_it_and_can_come_back()
    {
        var router = new ScannedDevice("AA", "10.0.0.1", "", DeviceTypes.Router, "");
        var phone = new ScannedDevice("BB", "10.0.0.2", "phone", DeviceTypes.Device, "");
        ScanChanges Scan(params ScannedDevice[] found) => _store.SaveScan("home", found, _now);

        Scan(router, phone);
        Assert.Empty(Scan(router).Left);
        Assert.Equal("BB", Assert.Single(Scan(router).Left).Mac);
        Assert.Empty(Scan(router).Left);

        var back = Scan(router, phone);
        Assert.Equal("BB", Assert.Single(back.Back).Mac);
        Assert.Empty(back.New);
    }

    [Fact]
    public void Nothing_leaves_while_the_router_of_the_network_is_not_seen()
    {
        var router = new ScannedDevice("AA", "10.0.0.1", "", DeviceTypes.Router, "");
        var phone = new ScannedDevice("BB", "10.0.0.2", "phone", DeviceTypes.Device, "");
        var other = new ScannedDevice("CC", "192.168.0.1", "", DeviceTypes.Router, "");

        _store.SaveScan("home", [router, phone], _now);
        for (var i = 0; i < 3; i++)
        {
            Assert.Empty(_store.SaveScan("home", [], _now).Left);
            Assert.Empty(_store.SaveScan("home", [other], _now).Left);
        }
    }

    [Fact]
    public void Automatic_scanning_is_remembered()
    {
        Assert.False(_store.AutoScan);
        _store.AutoScan = true;
        using var reopened = new NetLensStore(_path);
        Assert.True(reopened.AutoScan);
    }

    [Fact]
    public void Vendors_come_from_the_packed_registry_and_made_up_addresses_are_told_apart()
    {
        var folder = Path.GetDirectoryName(ThisFile())!;
        var vendors = OuiDatabase.Load(Path.Combine(folder, "..", "..", "data", "oui.tsv.gz"));

        Assert.True(vendors.Count > 30_000, $"{vendors.Count}");
        Assert.Contains("Nokia", vendors.Lookup("28:6F:B9:00:11:22"));
        Assert.Equal(OuiDatabase.RandomAddress, vendors.Lookup("DA:A1:19:00:11:22"));
        Assert.Equal("", vendors.Lookup("nonsense"));
    }

    // Reads the settings of this machine; a run without administrator rights sees its own profile.
    [Fact]
    public void The_real_system_can_be_read()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var state = new WindowsSystemProbe().Read();

        Assert.NotNull(state.Internet);
        Assert.NotEmpty(state.HostsHash ?? "");
        Assert.NotEmpty(state.Adapters ?? []);
        Assert.NotEmpty(state.Dns);
        Assert.NotEmpty(state.Proxy);
    }

    private static string ThisFile([System.Runtime.CompilerServices.CallerFilePath] string path = "") => path;
}
