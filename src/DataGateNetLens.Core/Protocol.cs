using System.Text.Json;

namespace DataGateNetLens.Core;

public enum RequestKind { Report, Events, MarkAllRead, Devices, Scan, SetAutoScan, Settings, SetRetention, ClearHistory, SetPlan, Export, Moment }

public sealed record ClientMessage(
    RequestKind Kind,
    ReportQuery? Query = null,
    string? Search = null,
    bool ImportantOnly = false,
    bool Enabled = false,
    int Days = 0,
    DataPlan? Plan = null);

/// <param name="RetentionDays">How long traffic history is kept.</param>
public sealed record ServiceSettings(int RetentionDays, DataPlan Plan);

public sealed record ServerMessage(
    LiveState? Live = null,
    TrafficReport? Report = null,
    IReadOnlyList<LogEvent>? Events = null,
    DeviceList? Devices = null,
    ServiceSettings? Settings = null,
    IReadOnlyList<ExportRow>? Export = null,
    TrafficReport? Moment = null);

/// <summary>Service and UI exchange one JSON message per line over a local pipe.</summary>
public static class Protocol
{
    public const string PipeName = "DataGateNetLens", DemoPipeName = PipeName + "-demo";

    public static string Serialize<T>(T message) => JsonSerializer.Serialize(message);

    public static T? Deserialize<T>(string line) => JsonSerializer.Deserialize<T>(line);
}
