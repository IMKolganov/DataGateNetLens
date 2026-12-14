using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DataGateNetLens.App.Localization;
using DataGateNetLens.App.Controls;
using DataGateNetLens.App.Services;
using DataGateNetLens.Core;

namespace DataGateNetLens.App.ViewModels;

public sealed record RangeOption(string Title, int Minutes)
{
    public override string ToString() => Title;
}

/// <summary>Picture at the start of a row: an image, else a line icon, else a short text.</summary>
public sealed record Mark(Bitmap? Image = null, Geometry? Glyph = null, string Text = "")
{
    public bool HasText => Image is null && Glyph is null && Text.Length > 0;
}

/// <param name="Filter">What a click on the row filters by.</param>
/// <param name="Toggles">Set on the last row of a long list, a click on it expands or folds the list.</param>
public sealed record UsageItem(Mark Lead, Mark Trail, string Name, string Size, double Down, double Up, string Tip,
    UsageFilter? Filter = null, UsageKind? Toggles = null, bool Selected = false);

/// <summary>A filter in force, shown above the lists. No filter means the selected part of the timeline.</summary>
public sealed record FilterChip(UsageFilter? Filter, string Title);

/// <summary>Who was behind the clicked point of the graph.</summary>
public sealed record MomentDetails(string Title, string Totals, string Note,
    IReadOnlyList<UsageItem> Apps, IReadOnlyList<UsageItem> Hosts);

public sealed partial class TrafficViewModel : ObservableObject
{
    private readonly ServiceClient _client;
    private readonly Dictionary<UsageKind, (string Value, string Name)> _filters = [];
    private readonly HashSet<UsageKind> _expanded = [];
    private DateTimeOffset? _selectedFrom, _selectedTo;
    private DateTimeOffset _overviewFrom, _overviewTo;
    private int _sinceRequest;

    public TrafficViewModel(ServiceClient client)
    {
        _client = client;
        Range = Ranges[2];
    }

    public IReadOnlyList<RangeOption> Ranges { get; } =
    [
        new(Strings.T("Range5Minutes"), 5), new(Strings.T("Range3Hours"), 180), new(Strings.T("Range24Hours"), 1440),
        new(Strings.T("RangeWeek"), 10080), new(Strings.T("RangeMonth"), 44640),
    ];

    [ObservableProperty] public partial RangeOption Range { get; set; }
    [ObservableProperty] public partial string Search { get; set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGraph), nameof(IsColumns), nameof(IsMap))]
    public partial string Mode { get; set; } = "graph";

    public bool IsGraph => Mode == "graph";
    public bool IsColumns => Mode == "columns";
    public bool IsMap => Mode == "map";

    [ObservableProperty] public partial ChartData? Graph { get; set; }
    [ObservableProperty] public partial ChartData? Timeline { get; set; }
    [ObservableProperty] public partial IReadOnlyList<UsageItem> Apps { get; set; } = [];
    [ObservableProperty] public partial IReadOnlyList<UsageItem> Hosts { get; set; } = [];
    [ObservableProperty] public partial IReadOnlyList<UsageItem> Types { get; set; } = [];
    [ObservableProperty] public partial IReadOnlyList<UsageItem> Countries { get; set; } = [];
    [ObservableProperty] public partial IReadOnlyDictionary<string, long>? MapTraffic { get; set; }

    [ObservableProperty] public partial string Down { get; set; } = Format.Bytes(0);
    [ObservableProperty] public partial string Up { get; set; } = Format.Bytes(0);
    [ObservableProperty] public partial string Total { get; set; } = Format.Bytes(0);
    [ObservableProperty] public partial string DownRate { get; set; } = Format.Rate(0);
    [ObservableProperty] public partial string UpRate { get; set; } = Format.Rate(0);
    [ObservableProperty] public partial double DownShare { get; set; } = 1;
    [ObservableProperty] public partial string Wan { get; set; } = Format.Bytes(0);
    [ObservableProperty] public partial string Lan { get; set; } = Format.Bytes(0);
    [ObservableProperty] public partial double WanDown { get; set; }
    [ObservableProperty] public partial double WanUp { get; set; }
    [ObservableProperty] public partial double LanDown { get; set; }
    [ObservableProperty] public partial double LanUp { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasChips))]
    public partial IReadOnlyList<FilterChip> Chips { get; set; } = [];

    public bool HasChips => Chips.Count > 0;

    [ObservableProperty] public partial double SelectionStart { get; set; }
    [ObservableProperty] public partial double SelectionEnd { get; set; } = 1;

    [ObservableProperty] public partial IReadOnlyList<TimelineDot> Dots { get; set; } = [];
    [ObservableProperty] public partial bool HasPlan { get; set; }
    [ObservableProperty] public partial string PlanText { get; set; } = "";
    [ObservableProperty] public partial double PlanShare { get; set; }

    private bool _exporting;
    private IReadOnlyList<TrafficPoint> _points = [];
    private (DateTimeOffset From, DateTimeOffset To)? _picked;

    /// <summary>While it is open the graph stands still, so the marked point stays where it was clicked.</summary>
    [ObservableProperty] public partial MomentDetails? Moment { get; set; }

    [RelayCommand]
    private void Pick(int index)
    {
        if (index < 0 || index >= _points.Count || _points.Count < 2 || Graph is null)
            return;

        var from = _points[index].Time;
        var to = from + (_points[1].Time - _points[0].Time) - TimeSpan.FromSeconds(1);
        _picked = (from, to);
        Graph = Graph with { Marker = index };
        Moment = new MomentDetails(MomentTitle(from, to), "", "", [], []);
        _client.Send(new ClientMessage(RequestKind.Moment, Query() with { From = from, To = to, Expanded = null }));
    }

    [RelayCommand]
    private void CloseMoment()
    {
        if (_picked is null)
            return;

        _picked = null;
        Moment = null;
        Graph = Graph is null ? null : Graph with { Marker = null };
        Request();
    }

    // History is kept by the minute, so that is what the title shows.
    private string MomentTitle(DateTimeOffset from, DateTimeOffset to)
    {
        static DateTimeOffset Minute(DateTimeOffset t) => DateTimeOffset.FromUnixTimeSeconds(t.ToUnixTimeSeconds() / 60 * 60);
        var start = Minute(from).ToLocalTime();
        var end = Minute(to).AddMinutes(1).ToLocalTime();
        var format = Range.Minutes <= 1440 ? "HH:mm" : "d MMM HH:mm";
        return $"{start.ToString(format, Strings.Culture)} – {end.ToString(format, Strings.Culture)}";
    }

    public void ApplyMoment(TrafficReport report)
    {
        if (_picked is not var (from, to) || report.RangeMinutes != Range.Minutes + 1)
            return;

        // An answer to an earlier click is recognised by its interval.
        if (report.From.ToUnixTimeSeconds() / 60 != from.ToUnixTimeSeconds() / 60)
            return;

        var total = report.Down + report.Up;
        var apps = report.Apps.Take(5).ToList();
        var hosts = report.Hosts.Take(5).ToList();
        Moment = new MomentDetails(MomentTitle(from, to),
            $"↓ {Format.Bytes(report.Down)}   ↑ {Format.Bytes(report.Up)}",
            total == 0 ? Strings.T("NoTraffic") : "",
            Items(UsageKind.App, apps, apps.Count, total,
                r => (AppMark(r.Path), CountryMark(r.Country), r.Name, r.Path ?? r.Name)),
            Items(UsageKind.Host, hosts, hosts.Count, total,
                r => (CountryMark(r.Country), AppMark(r.Path), r.Name, $"{r.Name}\n{r.Detail}")));
    }

    /// <summary>The text of a CSV file, ready to be saved wherever the user says.</summary>
    public event Action<string>? ExportReady;

    [RelayCommand]
    private void Export()
    {
        _exporting = true;
        _client.Send(new ClientMessage(RequestKind.Export, Query()));
    }

    public void Apply(IReadOnlyList<ExportRow> rows)
    {
        if (!_exporting)
            return;

        _exporting = false;
        IReadOnlyList<string> header =
        [
            Strings.T("App"), Strings.T("CsvPath"), Strings.T("Host"), Strings.T("CsvType"), Strings.T("Country"),
            Strings.T("CsvDown"), Strings.T("CsvUp"),
        ];
        var lines = rows.Select(r => (IReadOnlyList<string>)
        [
            r.App, r.Path ?? "", r.Host, Strings.Value("Type", r.Type), CountryNames.Get(r.Country),
            r.Down.ToString(), r.Up.ToString(),
        ]);
        // The spreadsheet of the user's language expects its own separator.
        ExportReady?.Invoke(Csv.Build(lines.Prepend(header), Strings.Culture.TextInfo.ListSeparator[0]));
    }

    private ReportQuery Query() => new(Range.Minutes, Search,
        _filters.Select(f => new UsageFilter(f.Key, f.Value.Value)).ToList(), _selectedFrom, _selectedTo, [.. _expanded]);

    [RelayCommand]
    private void SetMode(string mode) => Mode = mode;

    /// <summary>A click on a row: filter by it, or remove that filter, or expand or fold the list.</summary>
    [RelayCommand]
    private void Activate(UsageItem item)
    {
        CloseMoment();
        if (item.Toggles is { } list)
        {
            if (!_expanded.Remove(list))
                _expanded.Add(list);
        }
        else if (item.Filter is { } filter)
        {
            if (item.Selected)
                _filters.Remove(filter.Kind);
            else
                _filters[filter.Kind] = (filter.Value, item.Name);
        }

        UpdateChips();
        Request();
    }

    [RelayCommand]
    private void RemoveChip(FilterChip chip)
    {
        CloseMoment();
        if (chip.Filter is { } filter)
            _filters.Remove(filter.Kind);
        else
            ClearSelection();

        UpdateChips();
        Request();
    }

    [RelayCommand]
    private void Select(Selection selection)
    {
        CloseMoment();
        var span = _overviewTo - _overviewFrom;
        if (span <= TimeSpan.Zero)
            return;

        // The graph needs two points, which are two minutes except in the per second range.
        var shortest = Range.Minutes <= 5 ? TimeSpan.FromSeconds(10) : TimeSpan.FromMinutes(2);
        var from = _overviewFrom + span * selection.Start;
        var to = _overviewFrom + span * selection.End;
        if (to - from < shortest)
            to = from + shortest;
        if (to >= _overviewTo)
            from = from < _overviewTo - shortest ? from : _overviewTo - shortest;

        // An end left at the edge keeps following it as time goes on.
        _selectedFrom = selection.Start <= 0.001 ? null : from;
        _selectedTo = selection.End >= 0.999 || to >= _overviewTo ? null : to;
        PlaceHandles();
        UpdateChips();
        Request();
    }

    /// <summary>Carries filters and the selection over to the view model built after a language change.</summary>
    public void CopyFrom(TrafficViewModel other)
    {
        Mode = other.Mode;
        Search = other.Search;
        Range = Ranges.First(r => r.Minutes == other.Range.Minutes);
        foreach (var (kind, filter) in other._filters)
            _filters[kind] = filter;
        _expanded.UnionWith(other._expanded);
        (_selectedFrom, _selectedTo) = (other._selectedFrom, other._selectedTo);
        (_overviewFrom, _overviewTo) = (other._overviewFrom, other._overviewTo);
        PlaceHandles();
        UpdateChips();
    }

    private void ClearSelection()
    {
        _selectedFrom = _selectedTo = null;
        PlaceHandles();
    }

    private void PlaceHandles()
    {
        var span = _overviewTo - _overviewFrom;
        double Fraction(DateTimeOffset? time, double otherwise) =>
            time is { } t && span > TimeSpan.Zero ? Math.Clamp((t - _overviewFrom) / span, 0, 1) : otherwise;

        SelectionStart = Fraction(_selectedFrom, 0);
        SelectionEnd = Fraction(_selectedTo, 1);
    }

    private void UpdateChips()
    {
        var chips = _filters
            .OrderBy(f => f.Key)
            .Select(f => new FilterChip(new UsageFilter(f.Key, f.Value.Value),
                $"{Strings.T(f.Key == UsageKind.App ? "App" : f.Key.ToString())}: {f.Value.Name}"))
            .ToList();

        if (_selectedFrom is not null || _selectedTo is not null)
        {
            var format = Range.Minutes <= 5 ? "HH:mm:ss" : Range.Minutes <= 1440 ? "HH:mm" : "d MMM HH:mm";
            string Time(DateTimeOffset? time, DateTimeOffset otherwise) =>
                (time ?? otherwise).ToLocalTime().ToString(format, Strings.Culture);

            chips.Add(new FilterChip(null,
                $"{Strings.T("Period")}: {Time(_selectedFrom, _overviewFrom)} – {Time(_selectedTo, _overviewTo)}"));
        }

        if (!Chips.SequenceEqual(chips))
            Chips = chips;
    }

    partial void OnRangeChanged(RangeOption value)
    {
        CloseMoment();
        ClearSelection();
        UpdateChips();
        Request();
    }

    partial void OnSearchChanged(string value)
    {
        CloseMoment();
        Request();
    }

    public void Request()
    {
        _sinceRequest = 0;
        _client.Send(new ClientMessage(RequestKind.Report, Query()));
    }

    public void Apply(LiveState live)
    {
        HasPlan = live.PlanLimit > 0;
        if (HasPlan)
        {
            PlanShare = Math.Min(1, live.PlanUsed / (double)live.PlanLimit);
            PlanText = Strings.F("PlanUsed", Format.Bytes(live.PlanUsed), Format.Bytes(live.PlanLimit),
                live.PlanUsed * 100 / live.PlanLimit);
        }

        DownRate = Format.Rate(live.Down);
        UpRate = Format.Rate(live.Up);

        if (++_sinceRequest >= (Range.Minutes <= 5 ? 1 : 5))
            Request();
    }

    private TrafficReport? _held;
    private bool _holding;

    /// <summary>
    /// New lists rebuild the rows, which would swallow a click that is under way,
    /// so a report arriving while the mouse button is down waits for its release.
    /// </summary>
    public void Hold(bool holding)
    {
        _holding = holding;
        if (!holding && _held is { } report)
        {
            _held = null;
            Apply(report);
        }
    }

    public void Apply(TrafficReport report)
    {
        if (_holding)
        {
            _held = report;
            return;
        }

        // A late answer for a previously selected range would flash old data.
        if (report.RangeMinutes != Range.Minutes)
            return;

        (_overviewFrom, _overviewTo) = (report.OverviewFrom, report.OverviewTo);
        // The selected part has scrolled out of the range.
        if (_selectedTo < _overviewFrom)
            _selectedFrom = _selectedTo = null;
        PlaceHandles();
        UpdateChips();

        static (IReadOnlyList<ChartSeries> Series, long Max) Plot(IReadOnlyList<TrafficPoint> points) =>
            ([new(points.Select(p => (double)p.Down).ToList(), Palette.Download),
              new(points.Select(p => (double)p.Up).ToList(), Palette.Upload)],
             Math.Max(1024, points.Select(p => Math.Max(p.Down, p.Up)).DefaultIfEmpty().Max()));

        var (series, max) = Plot(report.Points);
        var (overview, overviewMax) = Plot(report.Overview);

        var seconds = report.Points.Count > 1 ? (report.Points[1].Time - report.Points[0].Time).TotalSeconds : 1;
        var unit = seconds <= 1 ? Strings.T("PerSecond") : Strings.F("PerMinutes", (int)Math.Round(seconds / 60));
        if (_picked is null)
        {
            _points = report.Points;
            Graph = new ChartData(series, max * 1.1, report.Points.Count, $"{Format.Bytes((long)(max * 1.1))} {unit}",
                report.From, report.To);
        }

        Timeline = new ChartData(overview, overviewMax * 1.1, report.Overview.Count,
            From: report.OverviewFrom, To: report.OverviewTo);

        var span = report.OverviewTo - report.OverviewFrom;
        IReadOnlyList<TimelineDot> dots = (report.Events ?? [])
            .Where(e => e.Time >= report.OverviewFrom && span > TimeSpan.Zero)
            .Select(e =>
            {
                var (_, color, title) = LogViewModel.Describe(e.Kind);
                var text = LogViewModel.Text(new LogEvent(0, e.Time, e.Kind, e.Subject, e.Message, null, true, true));
                return new TimelineDot(Math.Clamp((e.Time - report.OverviewFrom) / span, 0, 1), color,
                    $"{e.Time.ToLocalTime():HH:mm}  {title}: {e.Subject} {text}");
            })
            .ToList();
        if (!Dots.SequenceEqual(dots))
            Dots = dots;

        Down = Format.Bytes(report.Down);
        Up = Format.Bytes(report.Up);
        var total = report.Down + report.Up;
        Total = Format.Bytes(total);
        DownShare = total == 0 ? double.NaN : report.Down / (double)total;

        var wanDown = report.Down - report.LanDown;
        var wanUp = report.Up - report.LanUp;
        var larger = (double)Math.Max(1, Math.Max(wanDown + wanUp, report.LanDown + report.LanUp));
        Wan = Format.Bytes(wanDown + wanUp);
        Lan = Format.Bytes(report.LanDown + report.LanUp);
        (WanDown, WanUp) = (wanDown / larger, wanUp / larger);
        (LanDown, LanUp) = (report.LanDown / larger, report.LanUp / larger);

        Apps = Keep(Apps, Items(UsageKind.App, report.Apps, report.AppCount, total,
            r => (AppMark(r.Path), CountryMark(r.Country), r.Name, r.Path ?? r.Name)));
        Hosts = Keep(Hosts, Items(UsageKind.Host, report.Hosts, report.HostCount, total,
            r => (CountryMark(r.Country), AppMark(r.Path), r.Name, $"{r.Name}\n{r.Detail}")));
        Types = Keep(Types, Items(UsageKind.Type, report.Types, report.TypeCount, total,
            r => (new Mark(Glyph: TypeIcon(r.Name)), new Mark(), Strings.Value("Type", r.Name), Strings.Value("Type", r.Name))));
        // All countries arrive for the map, the list is cut here.
        var countries = _expanded.Contains(UsageKind.Country)
            ? report.Countries
            : [.. report.Countries.Take(NetLensStore.ShortRows)];
        Countries = Keep(Countries, Items(UsageKind.Country, countries, report.Countries.Count, total,
            r => (CountryMark(r.Name), new Mark(), CountryNames.Get(r.Name), CountryNames.Get(r.Name))));
        MapTraffic = report.Countries.ToDictionary(c => c.Name, c => c.Total);
    }

    // Replacing an unchanged list would reset the scroll position for nothing.
    private static IReadOnlyList<UsageItem> Keep(IReadOnlyList<UsageItem> old, IReadOnlyList<UsageItem> fresh) =>
        old.SequenceEqual(fresh) ? old : fresh;

    private List<UsageItem> Items(UsageKind kind, IReadOnlyList<UsageRow> rows, int count, long total,
        Func<UsageRow, (Mark Lead, Mark Trail, string Name, string Tip)> describe)
    {
        var max = (double)Math.Max(1, rows.Select(r => r.Total).DefaultIfEmpty().Max());
        var items = rows.Select(r =>
        {
            var (lead, trail, name, tip) = describe(r);
            var selected = _filters.TryGetValue(kind, out var filter) && filter.Value == r.Key;
            return new UsageItem(lead, trail, name, Format.Bytes(r.Total), r.Down / max, r.Up / max,
                $"{tip}\n↓ {Format.Bytes(r.Down)}  ↑ {Format.Bytes(r.Up)}", new UsageFilter(kind, r.Key),
                Selected: selected);
        }).ToList();

        var hidden = count - rows.Count;
        if (hidden > 0)
        {
            items.Add(new UsageItem(new Mark(Glyph: Icons.Dots), new Mark(), Strings.F("More", hidden),
                Format.Bytes(total - rows.Sum(r => r.Total)), 0, 0, "", Toggles: kind));
        }
        else if (_expanded.Contains(kind) && rows.Count > NetLensStore.ShortRows)
        {
            items.Add(new UsageItem(new Mark(Glyph: Icons.Dots), new Mark(), Strings.T("Less"), "", 0, 0, "", Toggles: kind));
        }

        return items;
    }

    private static Mark AppMark(string? path) =>
        AppIcons.Get(path) is { } icon ? new Mark(icon) : new Mark(Glyph: Icons.Window);

    private static Mark CountryMark(string country) => country switch
    {
        GeoIpDatabase.LocalNetwork => new Mark(Glyph: Icons.Network),
        GeoIpDatabase.Unknown or "" => new Mark(Glyph: Icons.Globe),
        _ => Flags.Get(country) is { } flag ? new Mark(flag) : new Mark(Text: country),
    };

    private static Geometry TypeIcon(string type) => type switch
    {
        "HTTPS" => Icons.Lock,
        "HTTP" => Icons.Globe,
        "DNS" or "mDNS" or "LLMNR" or "NetBIOS" or "SSDP" or "WS-Discovery" => Icons.Names,
        "OpenVPN" or "WireGuard" or "SSH" => Icons.Shield,
        "MySQL" or "PostgreSQL" or "MS SQL" or "MongoDB" or "Redis" => Icons.Database,
        "SMTP" or "IMAP" or "POP3" => Icons.Mail,
        "Remote Desktop" or "VNC" => Icons.Monitor,
        "IPP (printing)" => Icons.Printer,
        "NTP" => Icons.Clock,
        _ => Icons.Dots,
    };
}
