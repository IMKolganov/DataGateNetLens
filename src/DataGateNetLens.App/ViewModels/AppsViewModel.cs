using System.Collections.ObjectModel;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DataGateNetLens.App.Controls;
using DataGateNetLens.App.Services;
using DataGateNetLens.Core;

namespace DataGateNetLens.App.ViewModels;

public sealed partial class AppRowViewModel(string key, LiveApp app) : ObservableObject
{
    public string Key { get; } = key;
    public string Name { get; } = app.Name;
    public string? Path { get; } = app.Path;
    public Bitmap? Icon { get; } = AppIcons.Get(app.Path);

    public long TotalBytes { get; private set; }
    public long DownRate { get; private set; }
    public long UpRate { get; private set; }
    public bool HasPath => Path is not null;

    [ObservableProperty] public partial string Version { get; set; } = "";
    [ObservableProperty] public partial string Host { get; set; } = "";
    [ObservableProperty] public partial Bitmap? Flag { get; set; }
    [ObservableProperty] public partial Geometry? PlaceGlyph { get; set; }
    [ObservableProperty] public partial string More { get; set; } = "";
    [ObservableProperty] public partial string AllHosts { get; set; } = "";
    [ObservableProperty] public partial string Down { get; set; } = "";
    [ObservableProperty] public partial string Up { get; set; } = "";
    [ObservableProperty] public partial string Total { get; set; } = "";
    [ObservableProperty] public partial ChartData? Spark { get; set; }

    public void Update(LiveApp app)
    {
        TotalBytes = app.TotalDown + app.TotalUp;
        (DownRate, UpRate) = (app.Down, app.Up);
        Version = app.Version ?? "";
        Host = app.Hosts.Count > 0 ? app.Hosts[0].Name : "";
        var country = app.Hosts.Count > 0 ? app.Hosts[0].Country : "";
        Flag = Flags.Get(country);
        PlaceGlyph = Flag is not null || country.Length == 0 ? null
            : country == GeoIpDatabase.LocalNetwork ? Icons.Network : Icons.Globe;
        More = app.Hosts.Count > 1 ? $"+{app.Hosts.Count - 1}" : "";
        AllHosts = string.Join('\n', app.Hosts.Select(h => h.Name));
        Down = app.Down > 0 ? Format.Rate(app.Down) : "";
        Up = app.Up > 0 ? Format.Rate(app.Up) : "";
        Total = Format.Bytes(TotalBytes);
        Spark = new ChartData([new(app.Spark.Select(v => (double)v).ToList(), Palette.Download)],
            Math.Max(1, app.Spark.DefaultIfEmpty().Max()), 60);
    }
}

public sealed partial class AppsViewModel : ObservableObject
{
    private readonly Dictionary<string, AppRowViewModel> _all = new(StringComparer.OrdinalIgnoreCase);
    private int _ticks;

    public ObservableCollection<AppRowViewModel> Rows { get; } = [];

    [ObservableProperty] public partial string Search { get; set; } = "";

    partial void OnSearchChanged(string value) => Arrange();

    private string _sort = "total";
    private bool _ascending;

    /// <summary>A second click on the same column turns the order around.</summary>
    [RelayCommand]
    private void Sort(string column)
    {
        _ascending = column == _sort ? !_ascending : column == "name";
        _sort = column;
        Arrange();
    }

    private IEnumerable<AppRowViewModel> Sorted(IEnumerable<AppRowViewModel> rows)
    {
        if (_sort == "name")
        {
            return _ascending
                ? rows.OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)
                : rows.OrderByDescending(r => r.Name, StringComparer.CurrentCultureIgnoreCase);
        }

        Func<AppRowViewModel, long> value = _sort switch
        {
            "down" => r => r.DownRate,
            "up" => r => r.UpRate,
            _ => r => r.TotalBytes,
        };
        // Equal speeds, mostly zero, keep the biggest first.
        return (_ascending ? rows.OrderBy(value) : rows.OrderByDescending(value)).ThenByDescending(r => r.TotalBytes);
    }

    public void Apply(LiveState live)
    {
        var added = false;
        foreach (var app in live.Apps)
        {
            var key = app.Service is null ? app.Path ?? app.Name : $"{app.Path ?? app.Name}#{app.Service}";
            if (!_all.TryGetValue(key, out var row))
            {
                _all[key] = row = new AppRowViewModel(key, app);
                added = true;
            }

            row.Update(app);
        }

        // Rows are re-sorted only now and then, a list that jumps every second cannot be read.
        if (added || ++_ticks % 5 == 0)
            Arrange();
    }

    private void Arrange()
    {
        var wanted = Sorted(_all.Values
            .Where(r => Search.Length == 0 || r.Name.Contains(Search, StringComparison.CurrentCultureIgnoreCase)
                || r.AllHosts.Contains(Search, StringComparison.OrdinalIgnoreCase)))
            .ToList();

        foreach (var row in Rows.Except(wanted).ToList())
            Rows.Remove(row);

        for (var i = 0; i < wanted.Count; i++)
        {
            var current = Rows.IndexOf(wanted[i]);
            if (current < 0)
                Rows.Insert(i, wanted[i]);
            else if (current != i)
                Rows.Move(current, i);
        }
    }
}
