using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using DataGateNetLens.Core;

namespace DataGateNetLens.Platform.Windows;

/// <summary>Finds devices of the local IPv4 subnet with ARP requests.</summary>
public sealed partial class WindowsNetworkScanner : INetworkScanner
{
    // Larger subnets are limited to the /22 around our own address.
    private const int WidestPrefix = 22;

    [LibraryImport("iphlpapi.dll")]
    private static partial int SendARP(uint destination, uint source, [Out] byte[] mac, ref int length);

    public string NetworkName => Adapter()?.Name ?? "";

    public async Task<IReadOnlyList<ScannedDevice>> ScanAsync(CancellationToken token)
    {
        if (Adapter() is not { } adapter)
            return [];

        var prefix = Math.Max(adapter.Prefix, WidestPrefix);
        var mask = uint.MaxValue << (32 - prefix);
        var network = ToNumber(adapter.Address) & mask;
        var targets = Enumerable.Range(1, (int)(~mask) - 1).Select(i => FromNumber(network + (uint)i)).ToList();

        // SendARP blocks for seconds on silent addresses, so it gets dedicated parallelism.
        var found = new List<(IPAddress Ip, string Mac)>();
        await Task.Run(() => Parallel.ForEach(targets,
            new ParallelOptions { MaxDegreeOfParallelism = 64, CancellationToken = token },
            ip =>
            {
                var mac = ip.Equals(adapter.Address) ? adapter.Mac : Arp(ip);
                if (mac is null)
                    return;
                lock (found)
                    found.Add((ip, mac));
            }), token);

        return await Task.WhenAll(found.OrderBy(f => ToNumber(f.Ip)).Select(async f =>
        {
            var name = await NameAsync(f.Ip, token);
            var type = f.Ip.Equals(adapter.Address) ? DeviceTypes.ThisComputer
                : adapter.Gateways.Contains(f.Ip) ? DeviceTypes.Router : DeviceTypes.Device;
            var system = f.Ip.Equals(adapter.Address) ? "Windows" : "";
            return new ScannedDevice(f.Mac, f.Ip.ToString(), name, type, system);
        }));
    }

    private sealed record Lan(string Name, IPAddress Address, int Prefix, string Mac, IReadOnlyList<IPAddress> Gateways);

    private static Lan? Adapter() => NetworkInterface.GetAllNetworkInterfaces()
        .Where(n => n.OperationalStatus == OperationalStatus.Up
            && n.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.Wireless80211)
        .Select(n => (Adapter: n, Properties: n.GetIPProperties()))
        .Where(x => x.Properties.GatewayAddresses.Any(g => g.Address.AddressFamily == AddressFamily.InterNetwork))
        .SelectMany(x => x.Properties.UnicastAddresses
            .Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork)
            .Select(a => new Lan(x.Adapter.Name, a.Address, a.PrefixLength,
                Format(x.Adapter.GetPhysicalAddress().GetAddressBytes()),
                x.Properties.GatewayAddresses.Select(g => g.Address).ToList())))
        .FirstOrDefault();

    private static string? Arp(IPAddress ip)
    {
        var mac = new byte[6];
        var length = mac.Length;
        return SendARP(BitConverter.ToUInt32(ip.GetAddressBytes()), 0, mac, ref length) == 0 && length == 6
            ? Format(mac)
            : null;
    }

    private static async Task<string> NameAsync(IPAddress ip, CancellationToken token)
    {
        try
        {
            var entry = await Dns.GetHostEntryAsync(ip.ToString(), token).WaitAsync(TimeSpan.FromSeconds(3), token);
            return entry.HostName == ip.ToString() ? "" : entry.HostName;
        }
        catch (Exception e) when (e is SocketException or TimeoutException or ArgumentException)
        {
            return "";
        }
    }

    private static string Format(byte[] mac) => string.Join(':', mac.Select(b => b.ToString("X2")));

    private static uint ToNumber(IPAddress ip)
    {
        var b = ip.GetAddressBytes();
        return (uint)(b[0] << 24 | b[1] << 16 | b[2] << 8 | b[3]);
    }

    private static IPAddress FromNumber(uint n) =>
        new([(byte)(n >> 24), (byte)(n >> 16), (byte)(n >> 8), (byte)n]);
}
