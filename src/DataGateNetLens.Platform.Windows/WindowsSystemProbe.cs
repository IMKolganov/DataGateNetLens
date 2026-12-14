using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using DataGateNetLens.Core;
using Microsoft.Win32;

namespace DataGateNetLens.Platform.Windows;

/// <summary>Reads the network settings of Windows and the remote desktop sessions.</summary>
public sealed partial class WindowsSystemProbe : ISystemProbe
{
    private const string InternetSettings = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
    private static readonly Guid NetworkListManager = new("DCB00C01-570F-4A9B-8D69-199FDBA5723B");

    private const int ActiveState = 0, ConnectedState = 1;
    private const int UserName = 5, ClientName = 10, ProtocolType = 16;
    private const int RemoteDesktopProtocol = 2;

    [StructLayout(LayoutKind.Sequential)]
    private struct SessionInfo
    {
        public int Id;
        public nint Station;
        public int State;
    }

    [LibraryImport("wtsapi32.dll", EntryPoint = "WTSEnumerateSessionsW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EnumerateSessions(nint server, int reserved, int version, out nint sessions, out int count);

    [LibraryImport("wtsapi32.dll", EntryPoint = "WTSQuerySessionInformationW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool QuerySession(nint server, int session, int kind, out nint buffer, out int bytes);

    [LibraryImport("wtsapi32.dll", EntryPoint = "WTSFreeMemory")]
    private static partial void Free(nint memory);

    private readonly string _hosts = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.System), "drivers", "etc", "hosts");

    public SystemState Read()
    {
        var adapters = Adapters();
        return new SystemState(Dns(adapters), Proxy(), Internet(), _hosts, HostsHash(),
            adapters.Count == 0 ? null : adapters.Select(a => a.Description).Distinct().ToList(), Remote());
    }

    private static List<NetworkInterface> Adapters()
    {
        try
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.NetworkInterfaceType is not (NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel))
                .ToList();
        }
        catch (NetworkInformationException)
        {
            return [];
        }
    }

    private static Dictionary<string, string> Dns(List<NetworkInterface> adapters)
    {
        var result = new Dictionary<string, string>();
        foreach (var adapter in adapters.Where(a => a.OperationalStatus == OperationalStatus.Up))
        {
            try
            {
                // The site local IPv6 addresses are placeholders that Windows lists when there is no server.
                result[adapter.Name] = string.Join(", ", adapter.GetIPProperties().DnsAddresses
                    .Where(a => !(a.AddressFamily == AddressFamily.InterNetworkV6 && a.IsIPv6SiteLocal))
                    .Select(a => a.ToString())
                    .Order(StringComparer.Ordinal));
            }
            catch (NetworkInformationException)
            {
                // the adapter went away between the two calls
            }
        }

        return result;
    }

    // The proxy is a setting of the user, and the service runs as the system, so every loaded profile is read.
    private static Dictionary<string, string> Proxy()
    {
        var result = new Dictionary<string, string>();
        foreach (var user in Registry.Users.GetSubKeyNames())
        {
            if (!user.StartsWith("S-1-5-21-", StringComparison.Ordinal) || user.EndsWith("_Classes", StringComparison.Ordinal))
                continue;

            try
            {
                using var settings = Registry.Users.OpenSubKey($@"{user}\{InternetSettings}");
                if (settings is null)
                    continue;

                var parts = new List<string>();
                if (settings.GetValue("ProxyEnable") is 1 && settings.GetValue("ProxyServer") is string { Length: > 0 } server)
                    parts.Add(server);
                if (settings.GetValue("AutoConfigURL") is string { Length: > 0 } script)
                    parts.Add($"PAC {script}");
                result[user] = string.Join(", ", parts);
            }
            catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or IOException)
            {
                // another user's profile, visible only to the system
            }
        }

        return result;
    }

    // The same answer that decides the network icon in the taskbar.
    private static bool? Internet()
    {
        try
        {
            if (Type.GetTypeFromCLSID(NetworkListManager) is not { } type || Activator.CreateInstance(type) is not { } manager)
                return null;

            try
            {
                return (bool)((dynamic)manager).IsConnectedToInternet;
            }
            finally
            {
                Marshal.ReleaseComObject(manager);
            }
        }
        catch (Exception e) when (e is COMException or InvalidCastException)
        {
            return null;
        }
    }

    private string? HostsHash()
    {
        try
        {
            return File.Exists(_hosts) ? Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(_hosts))) : "";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static List<RemoteSession> Remote()
    {
        var result = new List<RemoteSession>();
        if (!EnumerateSessions(0, 0, 1, out var sessions, out var count))
            return result;

        try
        {
            var size = Marshal.SizeOf<SessionInfo>();
            for (var i = 0; i < count; i++)
            {
                var session = Marshal.PtrToStructure<SessionInfo>(sessions + i * size);
                if (session.State is ActiveState or ConnectedState && Protocol(session.Id) == RemoteDesktopProtocol)
                    result.Add(new RemoteSession(session.Id, Text(session.Id, ClientName), Text(session.Id, UserName)));
            }
        }
        finally
        {
            Free(sessions);
        }

        return result;
    }

    private static int Protocol(int session)
    {
        if (!QuerySession(0, session, ProtocolType, out var buffer, out _))
            return 0;

        try
        {
            return Marshal.ReadInt16(buffer);
        }
        finally
        {
            Free(buffer);
        }
    }

    private static string Text(int session, int kind)
    {
        if (!QuerySession(0, session, kind, out var buffer, out _))
            return "";

        try
        {
            return Marshal.PtrToStringUni(buffer) ?? "";
        }
        finally
        {
            Free(buffer);
        }
    }
}
