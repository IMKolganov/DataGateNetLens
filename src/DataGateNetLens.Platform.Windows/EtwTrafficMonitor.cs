using System.Net;
using System.Net.NetworkInformation;
using DataGateNetLens.Core;
using Microsoft.Diagnostics.Tracing;
using Microsoft.Diagnostics.Tracing.Parsers;
using Microsoft.Diagnostics.Tracing.Session;

namespace DataGateNetLens.Platform.Windows;

/// <summary>
/// Per-process traffic from the kernel ETW provider and host names from the DNS client provider.
/// No driver of our own is needed, but the process must be elevated.
/// </summary>
public sealed class EtwTrafficMonitor(HostNameCache hostNames, IProcessResolver processes) : ITrafficMonitor
{
    private const string NetworkSession = "DataGateNetLens-Network";
    private const string DnsSession = "DataGateNetLens-Dns";
    private const int DnsQueryCompleted = 3008;

    private TraceEventSession? _network;
    private TraceEventSession? _dns;
    private HashSet<IPAddress> _localAddresses = [];

    public event Action<TrafficEvent>? Traffic;

    public string Status { get; private set; } = MonitorStatus.NotStarted;

    public void Start()
    {
        if (TraceEventSession.IsElevated() != true)
        {
            Status = MonitorStatus.NeedsAdmin;
            return;
        }

        RefreshLocalAddresses();
        NetworkChange.NetworkAddressChanged += OnAddressChanged;
        StartNetwork();
        StartDns();
        Status = MonitorStatus.Monitoring;
    }

    private void StartNetwork()
    {
        _network = new TraceEventSession(NetworkSession);
        _network.EnableKernelProvider(
            KernelTraceEventParser.Keywords.NetworkTCPIP | KernelTraceEventParser.Keywords.Process);

        var kernel = _network.Source.Kernel;
        kernel.ProcessStart += e => processes.Started(e.ProcessID, e.ImageFileName);
        kernel.TcpIpRecv += e => Publish(e.ProcessID, TrafficDirection.Download, e.size, e.saddr, e.sport, e.daddr, e.dport);
        kernel.TcpIpSend += e => Publish(e.ProcessID, TrafficDirection.Upload, e.size, e.saddr, e.sport, e.daddr, e.dport);
        kernel.TcpIpRecvIPV6 += e => Publish(e.ProcessID, TrafficDirection.Download, e.size, e.saddr, e.sport, e.daddr, e.dport);
        kernel.TcpIpSendIPV6 += e => Publish(e.ProcessID, TrafficDirection.Upload, e.size, e.saddr, e.sport, e.daddr, e.dport);
        kernel.UdpIpRecv += e => Publish(e.ProcessID, TrafficDirection.Download, e.size, e.saddr, e.sport, e.daddr, e.dport);
        kernel.UdpIpSend += e => Publish(e.ProcessID, TrafficDirection.Upload, e.size, e.saddr, e.sport, e.daddr, e.dport);
        kernel.UdpIpRecvIPV6 += e => Publish(e.ProcessID, TrafficDirection.Download, e.size, e.saddr, e.sport, e.daddr, e.dport);
        kernel.UdpIpSendIPV6 += e => Publish(e.ProcessID, TrafficDirection.Upload, e.size, e.saddr, e.sport, e.daddr, e.dport);

        Process(_network, "etw-network");
    }

    private void StartDns()
    {
        _dns = new TraceEventSession(DnsSession);
        _dns.Source.Dynamic.All += OnDnsEvent;
        _dns.EnableProvider("Microsoft-Windows-DNS-Client");
        Process(_dns, "etw-dns");
    }

    private void OnDnsEvent(TraceEvent e)
    {
        if ((int)e.ID != DnsQueryCompleted
            || e.PayloadByName("QueryName") is not string name
            || e.PayloadByName("QueryResults") is not string results)
            return;

        // Results look like "type:  5 alias;::ffff:203.0.113.1;2001:db8::1;"
        foreach (var part in results.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (IPAddress.TryParse(part, out var address))
                hostNames.Learn((address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address).ToString(), name);
        }
    }

    private static void Process(TraceEventSession session, string name) =>
        new Thread(() => session.Source.Process()) { IsBackground = true, Name = name }.Start();

    // Which of the two addresses is remote differs between event kinds, so decide by our own addresses.
    private void Publish(int pid, TrafficDirection direction, int size,
        IPAddress source, int sourcePort, IPAddress destination, int destinationPort)
    {
        if (IPAddress.IsLoopback(source) || IPAddress.IsLoopback(destination))
            return;

        var destinationIsLocal = _localAddresses.Contains(destination);
        Traffic?.Invoke(new TrafficEvent(pid, direction, size,
            (destinationIsLocal ? source : destination).ToString(),
            destinationIsLocal ? sourcePort : destinationPort,
            destinationIsLocal ? destinationPort : sourcePort));
    }

    private void OnAddressChanged(object? sender, EventArgs e) => RefreshLocalAddresses();

    private void RefreshLocalAddresses() => _localAddresses = NetworkInterface.GetAllNetworkInterfaces()
        .SelectMany(n => n.GetIPProperties().UnicastAddresses)
        .Select(a => a.Address)
        .ToHashSet();

    public void Dispose()
    {
        NetworkChange.NetworkAddressChanged -= OnAddressChanged;
        _network?.Dispose();
        _dns?.Dispose();
    }
}
