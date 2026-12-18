using System.Collections.Concurrent;
using System.Diagnostics;
using DataGateNetLens.Core;

namespace DataGateNetLens.Platform.Windows;

public sealed class WindowsProcessResolver : IProcessResolver
{
    // For processes that were already running. Newer ones are announced through Started.
    private static readonly TimeSpan CacheLifetime = TimeSpan.FromSeconds(30);

    private readonly ConcurrentDictionary<int, (AppIdentity Identity, DateTime Expires)> _cache = new();
    private readonly ServiceMap _services = new();

    public AppIdentity Resolve(int processId)
    {
        var now = DateTime.UtcNow;
        var known = _cache.TryGetValue(processId, out var cached);
        if (known && cached.Expires > now)
            return cached.Identity;

        // A process that has exited keeps its name: its last packets arrive after it is gone.
        var identity = Identify(processId) ?? (known ? cached.Identity : new AppIdentity($"PID {processId}", null));
        _cache[processId] = (identity, now + CacheLifetime);
        return identity;
    }

    /// <summary>
    /// A new process has this id, so whatever was known about it belongs to another program.
    /// It is looked up at once because short-lived processes are gone by their first packet.
    /// </summary>
    public void Started(int processId, string imageName)
    {
        var identity = Identify(processId) ?? new AppIdentity(Path.GetFileNameWithoutExtension(imageName), null);
        _cache[processId] = (identity, DateTime.MaxValue);
    }

    private AppIdentity? Identify(int processId)
    {
        var identity = Query(processId);
        // A protected process has no path, only the name of its image.
        return identity is not null && IsServiceHost(identity)
            ? WithServices(identity, _services.Of(processId))
            : identity;
    }

    private static bool IsServiceHost(AppIdentity identity) =>
        (identity.Path is null ? identity.Name : Path.GetFileNameWithoutExtension(identity.Path))
            .Equals("svchost", StringComparison.OrdinalIgnoreCase)
        || identity.Path is not null && Path.GetFileName(identity.Path).Equals("svchost.exe", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// svchost.exe only hosts services, so the services are what the traffic belongs to.
    /// A process that cannot be matched to any keeps its plain identity.
    /// </summary>
    public static AppIdentity WithServices(AppIdentity identity, IReadOnlyList<ServiceMap.Service> services)
    {
        if (services.Count == 0)
            return identity;

        var ordered = services.OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var name = ordered.Count == 1
            ? ordered[0].Display
            : $"{identity.Name}: {string.Join(", ", ordered.Take(2).Select(s => s.Display))}"
                + (ordered.Count > 2 ? $" +{ordered.Count - 2}" : "");
        return identity with { Name = name, Service = string.Join(",", ordered.Select(s => s.Name)) };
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
