using System.Collections.Concurrent;
using System.Diagnostics;
using DataGateNetLens.Core;

namespace DataGateNetLens.Platform.Windows;

public sealed class WindowsProcessResolver : IProcessResolver
{
    // For processes that were already running. Newer ones are announced through Started.
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromSeconds(30);

    private readonly ConcurrentDictionary<int, (AppIdentity Identity, DateTime Expires)> _cache = new();

    public AppIdentity Resolve(int processId)
    {
        var now = DateTime.UtcNow;
        var known = _cache.TryGetValue(processId, out var cached);
        if (known && cached.Expires > now)
            return cached.Identity;

        // A process that has exited keeps its name: its last packets arrive after it is gone.
        var identity = Query(processId) ?? (known ? cached.Identity : new AppIdentity($"PID {processId}", null));
        _cache[processId] = (identity, now + CacheLifetime);
        return identity;
    }

    /// <summary>
    /// A new process has this id, so whatever was known about it belongs to another program.
    /// It is looked up at once because short-lived processes are gone by their first packet.
    /// </summary>
    public void Started(int processId, string imageName)
    {
        var identity = Query(processId) ?? new AppIdentity(Path.GetFileNameWithoutExtension(imageName), null);
        _cache[processId] = (identity, DateTime.MaxValue);
    }

    internal static AppIdentity? Query(int processId)
    {
        if (processId is 0 or 4)
            return new AppIdentity("System", null);

        try
        {
            using var process = Process.GetProcessById(processId);
            var name = process.ProcessName;
            try
            {
                var path = process.MainModule?.FileName;
                var info = path is null ? null : FileVersionInfo.GetVersionInfo(path);
                var title = info?.FileDescription?.Trim();
                return new AppIdentity(string.IsNullOrEmpty(title) ? name : title, path, info?.FileVersion);
            }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
            {
                return new AppIdentity(name, null); // protected process
            }
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException)
        {
            return null; // already exited
        }
    }
}
