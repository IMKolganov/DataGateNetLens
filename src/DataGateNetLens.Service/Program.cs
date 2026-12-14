using DataGateNetLens.Core;
using DataGateNetLens.Platform.Linux;
using DataGateNetLens.Platform.Windows;
using DataGateNetLens.Service;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddWindowsService(o => o.ServiceName = "DataGateNetLens");
builder.Services.AddSystemd();

var demo = args.Contains("--demo");

// Demo data is fake, so it never goes into the real history.
var dataDirectory = demo
    ? Path.Combine(Path.GetTempPath(), "DataGateNetLens-demo")
    : OperatingSystem.IsWindows()
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "DataGateNetLens")
        : "/var/lib/datagate-netlens";
Directory.CreateDirectory(dataDirectory);

builder.Services.AddSingleton(_ => new NetLensStore(Path.Combine(dataDirectory, "netlens.db")));
builder.Services.AddSingleton(_ => GeoIpDatabase.Load(
    Path.Combine(AppContext.BaseDirectory, "data", "dbip-country-lite.csv.gz")));
builder.Services.AddSingleton<HostNameCache>();
builder.Services.AddSingleton(_ => OuiDatabase.Load(Path.Combine(AppContext.BaseDirectory, "data", "oui.tsv.gz")));
builder.Services.AddSingleton<SystemWatcher>();
builder.Services.AddSingleton<SystemWatchService>();
if (demo)
    builder.Services.AddSingleton<ISystemProbe, SimulatedSystemProbe>();
else if (OperatingSystem.IsWindows())
    builder.Services.AddSingleton<ISystemProbe, WindowsSystemProbe>();
else
    builder.Services.AddSingleton<ISystemProbe, NoSystemProbe>();

if (demo)
{
    var simulation = new SimulatedTrafficMonitor();
    builder.Services.AddSingleton<ITrafficMonitor>(simulation);
    builder.Services.AddSingleton<IProcessResolver>(simulation);
    builder.Services.AddSingleton<IHostNameResolver>(simulation);
}
else
{
    builder.Services.AddSingleton<IHostNameResolver>(s => s.GetRequiredService<HostNameCache>());
    if (OperatingSystem.IsWindows())
    {
        builder.Services.AddSingleton<ITrafficMonitor, EtwTrafficMonitor>();
        builder.Services.AddSingleton<IProcessResolver, WindowsProcessResolver>();
    }
    else
    {
        builder.Services.AddSingleton<ITrafficMonitor, EbpfTrafficMonitor>();
        builder.Services.AddSingleton<IProcessResolver, ProcfsProcessResolver>();
    }
}

if (OperatingSystem.IsWindows())
{
    if (demo)
    {
        // The demo divides the real load between its invented programs.
        IResourceSampler machine = new WindowsResourceSampler();
        builder.Services.AddSingleton<IResourceSampler>(s => new SimulatedResourceSampler(
            machine, (SimulatedTrafficMonitor)s.GetRequiredService<ITrafficMonitor>()));
    }
    else
    {
        builder.Services.AddSingleton<IResourceSampler, WindowsResourceSampler>();
    }

    builder.Services.AddSingleton<INetworkScanner, WindowsNetworkScanner>();
}
else
{
    builder.Services.AddSingleton<IResourceSampler, NoResourceSampler>();
    builder.Services.AddSingleton<INetworkScanner, NoNetworkScanner>();
}

// Registered last, so it takes the place of the real scanner: the demo shows nothing of the real network.
if (demo)
    builder.Services.AddSingleton<INetworkScanner, SimulatedNetworkScanner>();

builder.Services.AddSingleton<TrafficCollector>();
builder.Services.AddSingleton<PlanWatcher>();
builder.Services.AddSingleton<DeviceScanService>();
// The demo has its own channel, so that it can run next to the installed service.
builder.Services.AddSingleton(s => ActivatorUtilities.CreateInstance<PipeServer>(s,
    demo ? Protocol.DemoPipeName : Protocol.PipeName));
builder.Services.AddHostedService<MonitorWorker>();

builder.Build().Run();
