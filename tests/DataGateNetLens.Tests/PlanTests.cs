using DataGateNetLens.Core;
using Xunit;

namespace DataGateNetLens.Tests;

public sealed class PlanTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("netlens-plan").FullName;
    private readonly NetLensStore _store;

    public PlanTests() => _store = new NetLensStore(Path.Combine(_folder, "netlens.db"));

    public void Dispose()
    {
        _store.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Theory]
    [InlineData("2026-03-20", 15, "2026-03-15")]
    [InlineData("2026-03-10", 15, "2026-02-15")]
    [InlineData("2026-01-01", 2, "2025-12-02")]
    public void A_month_starts_on_the_chosen_day(string now, int day, string start)
    {
        var plan = new DataPlan(PlanPeriod.Month, 1, day);

        Assert.Equal(DateTime.Parse(start), plan.PeriodStart(new DateTimeOffset(DateTime.Parse(now).AddHours(12))).LocalDateTime);
    }

    [Fact]
    public void Each_level_warns_once_and_local_traffic_is_not_counted()
    {
        var now = DateTimeOffset.Now;
        _store.Plan = new DataPlan(PlanPeriod.Day, 1000, 1);
        var watcher = new PlanWatcher(_store);
        Add(now, "DE", 850);
        Add(now, "LAN", 5000);

        var first = watcher.Check(now);
        watcher.Invalidate();
        var again = watcher.Check(now);
        Add(now, "US", 200);
        watcher.Invalidate();
        var full = watcher.Check(now);

        Assert.Equal((850, "80"), (first.Used, first.Warning!.Message));
        Assert.Null(again.Warning);
        Assert.Equal("100", full.Warning!.Message);
    }

    [Fact]
    public void An_export_follows_the_filters()
    {
        var now = DateTimeOffset.Now;
        Add(now, "DE", 10);
        Add(now, "US", 20);

        var rows = _store.Export(now, new ReportQuery(60, Filters: [new(UsageKind.Country, "US")]));

        Assert.Equal(20, Assert.Single(rows).Down);
    }

    [Fact]
    public void A_cell_cannot_become_a_formula_or_break_the_line()
    {
        var csv = Csv.Build([["=1+1", "a;b", "say \"hi\""]], ';');

        Assert.Equal("'=1+1;\"a;b\";\"say \"\"hi\"\"\"\r\n", csv);
    }

    private void Add(DateTimeOffset time, string country, long bytes)
    {
        _store.SeeApp("a", new AppIdentity("a", null), time);
        _store.AddTraffic(new Dictionary<TrafficKey, (long Down, long Up)>
        {
            [new TrafficKey(time.ToUnixTimeSeconds() / 60, "a", country, "HTTPS", country)] = (bytes, 0),
        }, new Dictionary<string, string>());
    }
}
