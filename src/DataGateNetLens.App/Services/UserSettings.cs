using System.Text.Json;
using DataGateNetLens.Core;

namespace DataGateNetLens.App.Services;

public sealed record WindowPlacement(int X, int Y, double Width, double Height, bool Maximized);

/// <summary>Choices of one user, saved as soon as they change.</summary>
public sealed class UserSettings
{
    public bool Notifications { get; set; } = true;
    public bool NotifyFirstActivity { get; set; } = true;
    public bool NotifyAppChanged { get; set; } = true;
    public bool NotifyNewDevice { get; set; } = true;
    public bool NotifyDataLimit { get; set; } = true;
    public bool NotifyRemoteDesktop { get; set; } = true;
    public bool NotifyNetworkSettings { get; set; } = true;
    public bool NotifyInternet { get; set; } = true;
    /// <summary>Off at first: phones come and go all day.</summary>
    public bool NotifyDevicePresence { get; set; }
    public bool CloseToTray { get; set; } = true;
    public bool TrayHintShown { get; set; }
    /// <summary>Set when the user turned off an autostart that the installer set up for everybody.</summary>
    public bool AutostartOff { get; set; }
    public WindowPlacement? Window { get; set; }

    public bool Wants(LogKind kind) => Notifications && kind switch
    {
        LogKind.FirstActivity => NotifyFirstActivity,
        LogKind.AppChanged => NotifyAppChanged,
        LogKind.NewDevice => NotifyNewDevice,
        LogKind.DataLimit => NotifyDataLimit,
        LogKind.RemoteDesktop => NotifyRemoteDesktop,
        LogKind.DnsChanged or LogKind.ProxyChanged or LogKind.HostsChanged or LogKind.AdaptersChanged => NotifyNetworkSettings,
        LogKind.InternetChanged => NotifyInternet,
        LogKind.DeviceLeft or LogKind.DeviceBack => NotifyDevicePresence,
        _ => true,
    };

    public static UserSettings Load(string? path = null)
    {
        try
        {
            return JsonSerializer.Deserialize<UserSettings>(System.IO.File.ReadAllText(path ?? DefaultPath)) ?? new();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return new();
        }
    }

    public void Save(string? path = null)
    {
        try
        {
            path ??= DefaultPath;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            System.IO.File.WriteAllText(path, JsonSerializer.Serialize(this));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // the choice then lasts only until the application closes
        }
    }

    private static string DefaultPath => UserData.File("settings.json");
}
