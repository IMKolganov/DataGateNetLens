using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace DataGateNetLens.Core;

/// <summary>
/// Names learned from the system's DNS answers, with a background reverse lookup for the rest.
/// </summary>
public sealed class HostNameCache : IHostNameResolver
{
    private readonly ConcurrentDictionary<string, string> _names = new();
    private readonly ConcurrentDictionary<string, byte> _requested = new();
    private readonly SemaphoreSlim _lookups = new(4);

    /// <summary>A name taken from a DNS answer wins over a reverse lookup.</summary>
    public void Learn(string address, string name) => _names[address] = name;

    public string Resolve(string address)
    {
        if (_names.TryGetValue(address, out var name))
            return name;

        if (_requested.TryAdd(address, 0))
            _ = ReverseAsync(address);

        return address;
    }

    private async Task ReverseAsync(string address)
    {
        await _lookups.WaitAsync();
        try
        {
            var entry = await Dns.GetHostEntryAsync(address);
            if (entry.HostName != address)
                _names.TryAdd(address, entry.HostName);
        }
        catch (Exception e) when (e is SocketException or ArgumentException)
        {
            // many addresses have no reverse record
        }
        finally
        {
            _lookups.Release();
        }
    }
}
