using System.Diagnostics;
using System.Runtime.InteropServices;
using DataGateNetLens.Core;

namespace DataGateNetLens.Platform.Windows;

/// <summary>CPU, memory, disk and GPU load. Counters that this machine lacks stay at zero.</summary>
public sealed partial class WindowsResourceSampler : IResourceSampler
{
    private readonly PerformanceCounter? _diskRead = Counter("PhysicalDisk", "Disk Read Bytes/sec", "_Total");
    private readonly PerformanceCounter? _diskWrite = Counter("PhysicalDisk", "Disk Write Bytes/sec", "_Total");
    private readonly ProcessSampler _processes = new();
    private Dictionary<string, CounterSample> _gpu = [];
    private (long Idle, long Total) _cpu;

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Length, MemoryLoad;
        public ulong TotalPhys, AvailPhys, TotalPageFile, AvailPageFile, TotalVirtual, AvailVirtual, AvailExtendedVirtual;
    }

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetSystemTimes(out long idle, out long kernel, out long user);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GlobalMemoryStatusEx(ref MemoryStatus status);

    public ResourceSample Sample()
    {
        var memory = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        GlobalMemoryStatusEx(ref memory);

        var engines = new Dictionary<int, Dictionary<string, double>>();
        var graphics = new Dictionary<int, long>();
        var load = GpuLoad(engines);
        ReadGpuMemoryByProcess(graphics);

        return new ResourceSample(DateTimeOffset.Now, Cpu(),
            (long)(memory.TotalPhys - memory.AvailPhys), (long)memory.TotalPhys,
            Read(_diskRead), Read(_diskWrite), load, GpuMemory(),
            _processes.Sample(new ProcessSampler.Gpu(engines, graphics)));
    }

    private double Cpu()
    {
        if (!GetSystemTimes(out var idle, out var kernel, out var user))
            return 0;

        var total = kernel + user; // kernel time already includes idle time
        var (idleDelta, totalDelta) = (idle - _cpu.Idle, total - _cpu.Total);
        var first = _cpu.Total == 0;
        _cpu = (idle, total);

        return first || totalDelta <= 0 ? 0 : Math.Clamp(100.0 * (totalDelta - idleDelta) / totalDelta, 0, 100);
    }

    // Windows reports one instance per process and engine. The busiest engine type is the GPU load.
    private double GpuLoad(Dictionary<int, Dictionary<string, double>> byProcess)
    {
        try
        {
            var data = new PerformanceCounterCategory("GPU Engine").ReadCategory()["Utilization Percentage"];
            if (data is null)
                return 0;

            var current = new Dictionary<string, CounterSample>();
            var engines = new Dictionary<string, double>();
            foreach (InstanceData instance in data.Values)
            {
                current[instance.InstanceName] = instance.Sample;
                if (!_gpu.TryGetValue(instance.InstanceName, out var previous))
                    continue;

                var type = instance.InstanceName[(instance.InstanceName.LastIndexOf('_') + 1)..];
                var load = CounterSample.Calculate(previous, instance.Sample);
                engines[type] = engines.GetValueOrDefault(type) + load;
                if (ProcessOf(instance.InstanceName) is { } process)
                {
                    if (!byProcess.TryGetValue(process, out var own))
                        byProcess[process] = own = [];
                    own[type] = own.GetValueOrDefault(type) + load;
                }
            }

            _gpu = current;
            return engines.Count == 0 ? 0 : Math.Clamp(engines.Values.Max(), 0, 100);
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return 0;
        }
    }

    private static long GpuMemory()
    {
        try
        {
            // Integrated adapters use shared memory, so both kinds are counted.
            var data = new PerformanceCounterCategory("GPU Adapter Memory").ReadCategory();
            return new[] { "Dedicated Usage", "Shared Usage" }
                .Sum(name => data[name]?.Values.Cast<InstanceData>().Sum(i => i.RawValue) ?? 0);
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return 0;
        }
    }

    // Instance names look like pid_1234_luid_...
    private static int? ProcessOf(string instance)
    {
        if (!instance.StartsWith("pid_", StringComparison.Ordinal))
            return null;

        var end = instance.IndexOf('_', 4);
        return end > 4 && int.TryParse(instance.AsSpan(4, end - 4), out var process) ? process : null;
    }

    private static void ReadGpuMemoryByProcess(Dictionary<int, long> memory)
    {
        try
        {
            var data = new PerformanceCounterCategory("GPU Process Memory").ReadCategory();
            foreach (var name in new[] { "Dedicated Usage", "Shared Usage" })
            {
                foreach (InstanceData instance in data[name]?.Values.Cast<InstanceData>() ?? [])
                {
                    if (ProcessOf(instance.InstanceName) is { } process)
                        memory[process] = memory.GetValueOrDefault(process) + instance.RawValue;
                }
            }
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            // no such counters on this machine
        }
    }

    private static PerformanceCounter? Counter(string category, string name, string instance)
    {
        try
        {
            var counter = new PerformanceCounter(category, name, instance, readOnly: true);
            counter.NextValue();
            return counter;
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception
            or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static long Read(PerformanceCounter? counter) => counter is null ? 0 : (long)counter.NextValue();
}
