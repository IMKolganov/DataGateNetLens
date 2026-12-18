using System.Net;
using System.Net.Sockets;

namespace DataGateNetLens.Core;

public static class TrafficTypes
{
    private static readonly Dictionary<int, string> Names = new()
    {
        [20] = "FTP", [21] = "FTP", [22] = "SSH", [23] = "Telnet", [25] = "SMTP", [53] = "DNS",
        [67] = "DHCP", [68] = "DHCP", [80] = "HTTP", [110] = "POP3", [123] = "NTP", [137] = "NetBIOS",
        [138] = "NetBIOS", [139] = "NetBIOS", [143] = "IMAP", [443] = "HTTPS", [445] = "SMB",
        [465] = "SMTP", [546] = "DHCPv6", [547] = "DHCPv6", [587] = "SMTP", [631] = "IPP (printing)",
        [993] = "IMAP", [995] = "POP3", [1194] = "OpenVPN", [1433] = "MS SQL", [1900] = "SSDP",
        [3306] = "MySQL", [3389] = "Remote Desktop", [3478] = "STUN", [3702] = "WS-Discovery",
        [5222] = "XMPP", [5353] = "mDNS", [5355] = "LLMNR", [5432] = "PostgreSQL", [5900] = "VNC",
        [6379] = "Redis", [8080] = "HTTP", [8443] = "HTTPS", [27017] = "MongoDB", [51820] = "WireGuard",
    };

    /// <summary>Ports from here on are picked by the system for the client side of a connection.</summary>
    private const int FirstDynamicPort = 49152;

    public const string Other = "Other";

    /// <summary>
    /// A known protocol, or "Other:port" for the service port of anything else, so that the unknown
    /// traffic can be told apart. Without a service port (two dynamic ports) it is just "Other".
    /// </summary>
    public static string Describe(int remotePort, int localPort)
    {
        if (Names.TryGetValue(remotePort, out var name) || Names.TryGetValue(localPort, out name))
            return name;

        var port = remotePort is > 0 and < FirstDynamicPort ? remotePort
            : localPort is > 0 and < FirstDynamicPort ? localPort
            : 0;
        return port == 0 ? Other : $"{Other}:{port}";
    }
}

public static class Addresses
{
    /// <summary>Private, link-local and multicast addresses count as the local network.</summary>
    public static bool IsLocalNetwork(IPAddress address)
    {
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();

        if (address.AddressFamily == AddressFamily.InterNetworkV6)
            return address.IsIPv6LinkLocal || address.IsIPv6Multicast || address.IsIPv6UniqueLocal
                || IPAddress.IsLoopback(address);

        var b = address.GetAddressBytes();
        return b[0] is 10 or 127
            || (b[0] == 172 && b[1] is >= 16 and <= 31)
            || (b[0] == 192 && b[1] == 168)
            || (b[0] == 169 && b[1] == 254)
            || (b[0] == 100 && b[1] is >= 64 and <= 127)
            || b[0] >= 224;
    }
}
