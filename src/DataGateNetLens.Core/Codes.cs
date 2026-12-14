namespace DataGateNetLens.Core;

// The service does not know the language of the user, so it sends and stores these.

public static class MonitorStatus
{
    public const string Monitoring = "monitoring", NeedsAdmin = "needs-admin", NotStarted = "not-started",
        Demo = "demo", Unsupported = "unsupported";
}

public static class DeviceTypes
{
    public const string ThisComputer = "this-computer", Router = "router", Device = "device";
}
