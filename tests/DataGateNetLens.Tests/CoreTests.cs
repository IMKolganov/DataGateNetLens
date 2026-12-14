using DataGateNetLens.Core;
using Xunit;

namespace DataGateNetLens.Tests;

public sealed class CoreTests : IDisposable
{
    private sealed class Fake : IProcessResolver, IHostNameResolver
    {
        public string Version = "1";
        public AppIdentity Resolve(int processId) => new("app", @"C:\app.exe", Version);
        public string Resolve(string address) => address == "203.0.113.1" ? "host.example.com" : address;
    }

    private readonly Fake _fake = new();
    private readonly NetLensStore _store = new(":memory:");
    private readonly GeoIpDatabase _geoIp = GeoIpDatabase.Parse(new StringReader(
        "203.0.113.0,203.0.113.255,DE\n2001:db8::,2001:db8::ffff,FR\n"));

    private TrafficCollector Collector() => new(_fake, _fake, _geoIp, _store);

    private static TrafficEvent Event(string ip, TrafficDirection direction, int bytes, int port = 443) =>
        new(1, direction, bytes, ip, port, 50_000);

    public void Dispose() => _store.Dispose();

    [Theory]
    [InlineData("203.0.113.9", "DE")]
    [InlineData("2001:db8::1", "FR")]
    [InlineData("192.168.1.10", "LAN")]
    [InlineData("8.8.8.8", "ZZ")]
    public void Country_is_found_by_address(string ip, string expected) =>
        Assert.Equal(expected, _geoIp.Lookup(ip));

    [Fact]
    public void Tick_reports_rates_once_and_keeps_totals()
    {
        var collector = Collector();
        collector.Add(Event("203.0.113.1", TrafficDirection.Download, 100));
        collector.Add(Event("203.0.113.1", TrafficDirection.Upload, 10));

        var first = collector.Tick(DateTimeOffset.Now, "ok", null);
        var second = collector.Tick(DateTimeOffset.Now, "ok", null);

        Assert.Equal((100, 10), (first.Down, first.Up));
        Assert.Equal(LogKind.FirstActivity, Assert.Single(first.NewEvents).Kind);
        Assert.Equal(0, second.Down);
        Assert.Equal(100, Assert.Single(second.Apps).TotalDown);
        Assert.Empty(second.NewEvents);
    }

    [Fact]
    public void Report_groups_history_and_applies_the_filter()
    {
        var collector = Collector();
        var now = DateTimeOffset.Now;
        collector.Add(Event("203.0.113.1", TrafficDirection.Download, 100));
        collector.Add(Event("192.168.1.10", TrafficDirection.Upload, 7, 5353));
        collector.Tick(now, "ok", null);

        var all = collector.Report(now, new ReportQuery(1440));
        var filtered = collector.Report(now, new ReportQuery(1440, "host.example"));

        Assert.Equal((100, 7, 0, 7), (all.Down, all.Up, all.LanDown, all.LanUp));
        Assert.Equal("host.example.com", all.Hosts[0].Name);
        Assert.Equal(["HTTPS", "mDNS"], all.Types.Select(t => t.Name));
        Assert.Equal(["DE", "LAN"], all.Countries.Select(c => c.Name));
        Assert.Equal(107, all.Points.Sum(p => p.Down + p.Up));
        Assert.Equal((100, 0), (filtered.Down, filtered.Up));
    }

    [Fact]
    public void A_host_is_shown_with_the_app_that_used_it_most()
    {
        var now = DateTimeOffset.Now;
        var minute = now.ToUnixTimeSeconds() / 60;
        var rows = new Dictionary<TrafficKey, (long Down, long Up)>();
        // "z" sorts after "a", so picking by name would give the wrong one.
        foreach (var (app, bytes) in new[] { ("a", 1000L), ("z", 10L) })
        {
            _store.SeeApp(app, new AppIdentity(app, $@"C:\{app}.exe"), now);
            rows[new TrafficKey(minute, app, "203.0.113.1", "HTTPS", "DE")] = (bytes, 0);
        }

        _store.AddTraffic(rows, new Dictionary<string, string>());
        var host = Assert.Single(_store.Report(now, 60, null).Hosts);

        Assert.Equal((@"C:\a.exe", "a", 1010L), (host.Path, host.Detail, host.Total));
    }

    [Fact]
    public void Filters_narrow_every_list_and_both_graphs()
    {
        var now = DateTimeOffset.Now;
        Store(now, ("a", "203.0.113.1", "HTTPS", "DE", 100), ("a", "10.0.0.1", "DNS", "LAN", 20), ("b", "203.0.113.1", "HTTPS", "DE", 3));

        var report = _store.Report(now, new ReportQuery(60,
            Filters: [new(UsageKind.App, "a"), new(UsageKind.Country, "DE")]));

        Assert.Equal(100, report.Down);
        Assert.Equal("a", Assert.Single(report.Apps).Key);
        Assert.Equal("203.0.113.1", Assert.Single(report.Hosts).Key);
        Assert.Equal("HTTPS", Assert.Single(report.Types).Key);
        Assert.Equal(100, report.Overview.Sum(p => p.Down));
        Assert.Equal(100, report.Points.Sum(p => p.Down));
    }

    [Fact]
    public void A_selected_part_limits_the_lists_but_not_the_timeline()
    {
        var now = DateTimeOffset.Now;
        Store(now.AddMinutes(-30), ("a", "203.0.113.1", "HTTPS", "DE", 100));
        Store(now, ("b", "203.0.113.1", "HTTPS", "DE", 7));

        var report = _store.Report(now, new ReportQuery(60, From: now.AddMinutes(-40), To: now.AddMinutes(-20)));
        var gone = _store.Report(now, new ReportQuery(60, From: now.AddMinutes(-300), To: now.AddMinutes(-200)));

        Assert.Equal((100, 100), (report.Down, report.Points.Sum(p => p.Down)));
        Assert.Equal(107, report.Overview.Sum(p => p.Down));
        Assert.Equal("a", Assert.Single(report.Apps).Key);
        Assert.Equal(107, gone.Down);
    }

    [Fact]
    public void A_long_list_is_cut_until_it_is_expanded()
    {
        var now = DateTimeOffset.Now;
        Store(now, [.. Enumerable.Range(0, 40).Select(i => ("a", $"10.0.0.{i}", "DNS", "LAN", 100L - i))]);

        var cut = _store.Report(now, new ReportQuery(60));
        var full = _store.Report(now, new ReportQuery(60, Expanded: [UsageKind.Host]));

        Assert.Equal((NetLensStore.ShortRows, 40, 40), (cut.Hosts.Count, cut.HostCount, full.Hosts.Count));
        Assert.Equal(cut.Down, full.Hosts.Sum(h => h.Down));
    }

    private void Store(DateTimeOffset time, params (string App, string Ip, string Type, string Country, long Down)[] traffic)
    {
        var minute = time.ToUnixTimeSeconds() / 60;
        var rows = new Dictionary<TrafficKey, (long Down, long Up)>();
        foreach (var t in traffic)
        {
            _store.SeeApp(t.App, new AppIdentity(t.App, null), time);
            rows[new TrafficKey(minute, t.App, t.Ip, t.Type, t.Country)] = (t.Down, 0);
        }

        _store.AddTraffic(rows, new Dictionary<string, string>());
    }

    [Fact]
    public void A_new_version_of_a_known_app_is_logged_after_restart()
    {
        var first = Collector();
        first.Add(Event("203.0.113.1", TrafficDirection.Download, 1));
        first.Tick(DateTimeOffset.Now, "ok", null);

        _fake.Version = "2";
        var second = Collector();
        second.Add(Event("203.0.113.1", TrafficDirection.Download, 1));

        Assert.Equal(LogKind.AppChanged, Assert.Single(second.Tick(DateTimeOffset.Now, "ok", null).NewEvents).Kind);
        Assert.Equal(2, _store.UnreadCount());
        _store.MarkAllRead();
        Assert.Equal(0, _store.UnreadCount());
    }

    [Fact]
    public void Only_devices_appearing_after_the_first_scan_are_new()
    {
        var router = new ScannedDevice("AA", "10.0.0.1", "", "Роутер", "");
        var phone = new ScannedDevice("BB", "10.0.0.2", "phone", "Устройство", "");

        Assert.Empty(_store.SaveScan("home", [router], DateTimeOffset.Now).New);
        Assert.Equal("BB", Assert.Single(_store.SaveScan("home", [router, phone], DateTimeOffset.Now).New).Mac);
    }

    [Fact]
    public void Messages_fit_on_one_line()
    {
        var collector = Collector();
        collector.Add(Event("203.0.113.1", TrafficDirection.Download, 100));
        var line = Protocol.Serialize(new ServerMessage(Live: collector.Tick(DateTimeOffset.Now, "ok", null)));

        Assert.DoesNotContain('\n', line);
        Assert.Equal(100, Protocol.Deserialize<ServerMessage>(line)!.Live!.Down);
    }
}
