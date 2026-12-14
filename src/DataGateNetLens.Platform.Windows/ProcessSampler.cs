using System.Runtime.InteropServices;
using DataGateNetLens.Core;

namespace DataGateNetLens.Platform.Windows;

/// <summary>
/// What every program takes of the processor, memory and input/output. One system call returns all
/// processes, including protected ones that cannot be opened one by one.
/// </summary>
internal sealed partial class ProcessSampler
{
    private const int SystemProcessInformation = 5;
    private const int LengthMismatch = unchecked((int)0xC0000004);

    private sealed record Seen(long Created, AppIdentity Identity, long Time, long Read, long Write);

    internal sealed record Gpu(Dictionary<int, Dictionary<string, double>> Engines, Dictionary<int, long> Memory);

    private Dictionary<int, Seen> _seen = [];
    private IntPtr _buffer;
    private int _size = 1 << 20;
    private long _sampledAt;

    [LibraryImport("ntdll.dll")]
    private static partial int NtQuerySystemInformation(int type, IntPtr buffer, int size, out int needed);

    public IReadOnlyList<ProcessUsage> Sample(Gpu gpu)
    {
        // The offsets below are those of 64 bit Windows.
        if (IntPtr.Size != 8 || !Read())
            return [];

        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        var elapsed = _sampledAt == 0 ? 0 : (now - _sampledAt) / (double)System.Diagnostics.Stopwatch.Frequency;
        _sampledAt = now;

        var seen = new Dictionary<int, Seen>();
        var groups = new Dictionary<string, Group>(StringComparer.OrdinalIgnoreCase);

        for (var entry = _buffer; ; )
        {
            var pid = (int)Marshal.ReadInt64(entry, 80);
            if (pid != 0) // the idle process is the absence of load
                Add(entry, pid, elapsed, gpu, seen, groups);

            var next = Marshal.ReadInt32(entry);
            if (next == 0)
                break;
            entry += next;
        }

        _seen = seen;
        return groups.Values.Select(g => g.ToUsage()).ToList();
    }

    private void Add(IntPtr entry, int pid, double elapsed, Gpu gpu,
        Dictionary<int, Seen> seen, Dictionary<string, Group> groups)
    {
        var created = Marshal.ReadInt64(entry, 32);
        var time = Marshal.ReadInt64(entry, 40) + Marshal.ReadInt64(entry, 48); // 100 ns units
        var read = Marshal.ReadInt64(entry, 232);
        var write = Marshal.ReadInt64(entry, 240);

        // A reused id belongs to another program, so the creation time has to match too.
        var known = _seen.TryGetValue(pid, out var previous) && previous.Created == created;
        var identity = known ? previous!.Identity : Identify(entry, pid);
        seen[pid] = new Seen(created, identity, time, read, write);

        var key = identity.Path ?? identity.Name;
        if (!groups.TryGetValue(key, out var group))
            groups[key] = group = new Group(identity);

        group.Processes++;
        group.Memory += Marshal.ReadInt64(entry, 8); // private working set, as Task Manager shows
        if (known && elapsed > 0)
        {
            group.Cpu += (time - previous!.Time) / (elapsed * TimeSpan.TicksPerSecond * Environment.ProcessorCount) * 100;
            group.Read += (long)(Math.Max(0, read - previous.Read) / elapsed);
            group.Write += (long)(Math.Max(0, write - previous.Write) / elapsed);
        }

        group.GpuMemory += gpu.Memory.GetValueOrDefault(pid);
        if (gpu.Engines.TryGetValue(pid, out var engines))
        {
            foreach (var (engine, load) in engines)
                group.Engines[engine] = group.Engines.GetValueOrDefault(engine) + load;
        }
    }

    private static AppIdentity Identify(IntPtr entry, int pid)
    {
        var length = Marshal.ReadInt16(entry, 56) / 2;
        var text = Marshal.ReadIntPtr(entry, 64);
        var image = text == IntPtr.Zero ? "" : Marshal.PtrToStringUni(text, length);
        if (image.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            image = image[..^4];

        return WindowsProcessResolver.Query(pid) ?? new AppIdentity(image.Length > 0 ? image : $"PID {pid}", null);
    }

    private bool Read()
    {
        // The list grows between calls, so the buffer gets some room above what was asked for.
        for (var attempt = 0; attempt < 4; attempt++)
        {
            if (_buffer == IntPtr.Zero)
                _buffer = Marshal.AllocHGlobal(_size);

            var status = NtQuerySystemInformation(SystemProcessInformation, _buffer, _size, out var needed);
            if (status >= 0)
                return true;
            if (status != LengthMismatch)
                return false;

            Marshal.FreeHGlobal(_buffer);
            _buffer = IntPtr.Zero;
            _size = Math.Max(needed, _size) + (1 << 16);
        }

        return false;
    }

    private sealed class Group(AppIdentity identity)
    {
        public int Processes;
        public double Cpu;
        public long Memory, Read, Write, GpuMemory;
        public Dictionary<string, double> Engines { get; } = [];

        // As for the whole machine, the load of a program is that of its busiest kind of engine.
        public ProcessUsage ToUsage() => new(identity.Name, identity.Path, Math.Clamp(Cpu, 0, 100), Memory,
            Read, Write, Math.Clamp(Engines.Count == 0 ? 0 : Engines.Values.Max(), 0, 100), GpuMemory, Processes);
    }
}
