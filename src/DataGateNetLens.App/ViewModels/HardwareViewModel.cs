using System.Collections.ObjectModel;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DataGateNetLens.App.Localization;
using DataGateNetLens.App.Controls;
using DataGateNetLens.App.Services;
using DataGateNetLens.Core;

namespace DataGateNetLens.App.ViewModels;

public sealed partial class ProcessRow(string key, ProcessUsage usage) : ObservableObject
{
    public string Key { get; } = key;
    public string Name { get; } = usage.Name;
    public string? Path { get; } = usage.Path;
    public Bitmap? Icon { get; } = AppIcons.Get(usage.Path);
    public ProcessUsage Usage { get; private set; } = usage;

    [ObservableProperty] public partial string Cpu { get; set; } = "";
    [ObservableProperty] public partial string Memory { get; set; } = "";
    [ObservableProperty] public partial string Read { get; set; } = "";
    [ObservableProperty] public partial string Write { get; set; } = "";
    [ObservableProperty] public partial string Gpu { get; set; } = "";
    [ObservableProperty] public partial string GpuMemory { get; set; } = "";
    [ObservableProperty] public partial string Tip { get; set; } = "";
    [ObservableProperty] public partial bool Selected { get; set; }

    public void Update(ProcessUsage usage)
    {
        Usage = usage;
        // Empty cells instead of zeroes let the busy programs stand out.
        Cpu = usage.Cpu >= 0.05 ? $"{usage.Cpu.ToString("0.0", Strings.Culture)} %" : "";
        Memory = Format.Bytes(usage.Memory);
        Read = usage.Read > 0 ? Format.Rate(usage.Read) : "";
        Write = usage.Write > 0 ? Format.Rate(usage.Write) : "";
        Gpu = usage.Gpu >= 0.05 ? $"{usage.Gpu.ToString("0.0", Strings.Culture)} %" : "";
        GpuMemory = usage.GpuMemory > 0 ? Format.Bytes(usage.GpuMemory) : "";
        Tip = $"{Path ?? Name}\n{Strings.F("ProcessCount", usage.Processes)}";
    }
}

public sealed partial class HardwareViewModel : ObservableObject
{
    private const int Seconds = 300;
    private static readonly Color Line = Color.Parse("#8DBBF0");
    private static readonly Color Second = Color.Parse("#B79BE8");

    private readonly List<(ResourceSample Sample, Dictionary<string, ProcessUsage> Programs)> _samples = [];
    private readonly Dictionary<string, ProcessRow> _all = new(StringComparer.OrdinalIgnoreCase);
    private string? _selected;
    private string _selectedName = "";
    private string _sort = "cpu";
    private bool _ascending;
    private int _ticks;

    [ObservableProperty] public partial ChartData? Cpu { get; set; }
    [ObservableProperty] public partial ChartData? Memory { get; set; }
    [ObservableProperty] public partial ChartData? Disk { get; set; }
    [ObservableProperty] public partial ChartData? Gpu { get; set; }

    [ObservableProperty] public partial string CpuText { get; set; } = "—";
    [ObservableProperty] public partial string MemoryText { get; set; } = "—";
    [ObservableProperty] public partial string DiskReadText { get; set; } = "—";
    [ObservableProperty] public partial string DiskWriteText { get; set; } = "—";
    [ObservableProperty] public partial string GpuText { get; set; } = "—";
    [ObservableProperty] public partial string GpuMemoryText { get; set; } = "—";

    public ObservableCollection<ProcessRow> Rows { get; } = [];

    [ObservableProperty] public partial string Search { get; set; } = "";

    /// <summary>Whose load the charts show.</summary>
    [ObservableProperty] public partial string Subject { get; set; } = Strings.T("WholeComputer");

    [ObservableProperty] public partial bool HasSelection { get; set; }

    /// <summary>Set while the pointer is over the list, so that rows do not move away from under it.</summary>
    public bool Frozen { get; set; }

    partial void OnSearchChanged(string value) => Arrange();

    [RelayCommand]
    private void Sort(string column)
    {
        _ascending = column == _sort ? !_ascending : column == "name";
        _sort = column;
        Arrange();
    }

    /// <summary>A click on a program shows its own charts, a second one returns to the whole computer.</summary>
    [RelayCommand]
    private void Select(ProcessRow? row)
    {
        var key = row is null || row.Key == _selected ? null : row.Key;
        _selected = key;
        _selectedName = key is null ? "" : row!.Name;
        foreach (var other in _all.Values)
            other.Selected = other.Key == key;
        HasSelection = key is not null;
        Draw();
    }

    public void Apply(ResourceSample sample)
    {
        var programs = new Dictionary<string, ProcessUsage>(StringComparer.OrdinalIgnoreCase);
        foreach (var usage in sample.Processes ?? [])
            programs[usage.Path ?? usage.Name] = usage;

        _samples.Add((sample with { Processes = null }, programs));
        if (_samples.Count > Seconds)
            _samples.RemoveAt(0);

        var changed = false;
        foreach (var (key, usage) in programs)
        {
            if (!_all.TryGetValue(key, out var row))
            {
                _all[key] = row = new ProcessRow(key, usage) { Selected = key == _selected };
                changed = true;
            }

            row.Update(usage);
        }

        foreach (var key in _all.Keys.Where(k => !programs.ContainsKey(k)).ToList())
        {
            _all.Remove(key);
            changed = true;
        }

        if (!Frozen && (++_ticks % 3 == 0 || changed))
            Arrange();

        Draw();
    }

    private void Arrange()
    {
        var rows = _all.Values.Where(r => Search.Length == 0
            || r.Name.Contains(Search, StringComparison.CurrentCultureIgnoreCase));

        Func<ProcessRow, double> value = _sort switch
        {
            "memory" => r => r.Usage.Memory,
            "read" => r => r.Usage.Read,
            "write" => r => r.Usage.Write,
            "gpu" => r => r.Usage.Gpu,
            "gpumemory" => r => r.Usage.GpuMemory,
            _ => r => r.Usage.Cpu,
        };
        var wanted = _sort == "name"
            ? (_ascending
                ? rows.OrderBy(r => r.Name, StringComparer.CurrentCultureIgnoreCase)
                : rows.OrderByDescending(r => r.Name, StringComparer.CurrentCultureIgnoreCase)).ToList()
            : (_ascending ? rows.OrderBy(value) : rows.OrderByDescending(value))
                .ThenByDescending(r => r.Usage.Memory).ToList();

        var keep = wanted.ToHashSet();
        for (var i = Rows.Count - 1; i >= 0; i--)
        {
            if (!keep.Contains(Rows[i]))
                Rows.RemoveAt(i);
        }

        for (var i = 0; i < wanted.Count; i++)
        {
            if (i < Rows.Count && Rows[i] == wanted[i])
                continue;

            var current = Rows.IndexOf(wanted[i]);
            if (current < 0)
                Rows.Insert(i, wanted[i]);
            else
                Rows.Move(current, i);
        }
    }

    private void Draw()
    {
        if (_samples.Count == 0)
            return;

        var last = _samples[^1].Sample;
        CpuText = $"{last.CpuPercent:0} %";
        MemoryText = Format.Bytes(last.MemoryUsed);
        DiskReadText = Format.Rate(last.DiskRead);
        DiskWriteText = Format.Rate(last.DiskWrite);
        GpuText = $"{last.GpuPercent:0} %";
        GpuMemoryText = Format.Bytes(last.GpuMemory);

        if (_selected is null)
        {
            Subject = Strings.T("WholeComputer");
            Cpu = Chart($"{Strings.T("Cpu")}, 100 %", 100, (s => s.Sample.CpuPercent, Line));
            Memory = Chart($"{Strings.T("Memory")}, {Format.Bytes(last.MemoryTotal)}", last.MemoryTotal,
                (s => s.Sample.MemoryUsed, Line));
            var disk = Math.Max(1 << 20, _samples.Max(s => Math.Max(s.Sample.DiskRead, s.Sample.DiskWrite)));
            Disk = Chart($"{Strings.T("Disk")}, {Format.Rate(disk)}", disk,
                (s => s.Sample.DiskRead, Line), (s => s.Sample.DiskWrite, Second));
            Gpu = Chart($"{Strings.T("Gpu")}, 100 %", 100, (s => s.Sample.GpuPercent, Line));
            return;
        }

        // One program is small next to the whole machine, so its charts scale to its own peaks.
        Func<(ResourceSample Sample, Dictionary<string, ProcessUsage> Programs), double> Of(Func<ProcessUsage, double> value) =>
            s => s.Programs.TryGetValue(_selected, out var usage) ? value(usage) : 0;
        double Peak(double least, Func<ProcessUsage, double> value) => Math.Max(least, _samples.Max(Of(value)) * 1.1);

        Subject = _selectedName;
        var cpu = Peak(5, u => u.Cpu);
        Cpu = Chart($"{Strings.T("Cpu")}, {cpu:0} %", cpu, (Of(u => u.Cpu), Line));
        var memory = Peak(1 << 20, u => u.Memory);
        Memory = Chart($"{Strings.T("Memory")}, {Format.Bytes((long)memory)}", memory, (Of(u => u.Memory), Line));
        var io = Peak(1 << 16, u => Math.Max(u.Read, u.Write));
        Disk = Chart($"{Strings.T("InputOutput")}, {Format.Rate((long)io)}", io,
            (Of(u => u.Read), Line), (Of(u => u.Write), Second));
        var gpu = Peak(5, u => u.Gpu);
        Gpu = Chart($"{Strings.T("Gpu")}, {gpu:0} %", gpu, (Of(u => u.Gpu), Line));
    }

    private ChartData Chart(string label, double max,
        params (Func<(ResourceSample Sample, Dictionary<string, ProcessUsage> Programs), double> Value, Color Color)[] series) =>
        new([.. series.Select(s => new ChartSeries(_samples.Select(s.Value).ToList(), s.Color))], max, Seconds, label,
            _samples[^1].Sample.Time.AddSeconds(-Seconds), _samples[^1].Sample.Time);
}
