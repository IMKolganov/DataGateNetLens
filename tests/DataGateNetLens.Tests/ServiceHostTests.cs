using DataGateNetLens.Core;
using DataGateNetLens.Platform.Windows;
using Xunit;

namespace DataGateNetLens.Tests;

public class ServiceHostTests
{
    [Theory]
    [InlineData(443, 55000, "HTTPS")]
    [InlineData(55000, 7680, "Other:7680")]
    [InlineData(7680, 55000, "Other:7680")]
    [InlineData(50000, 60000, "Other")]
    [InlineData(0, 0, "Other")]
    public void Unknown_traffic_is_told_apart_by_its_service_port(int remote, int local, string expected) =>
        Assert.Equal(expected, TrafficTypes.Describe(remote, local));
}

[System.Runtime.Versioning.SupportedOSPlatform("windows")]
public class WindowsServiceHostTests
{
    [Fact]
    public void One_service_gives_the_host_process_its_name()
    {
        var host = new AppIdentity("Host Process for Windows Services", @"C:\Windows\System32\svchost.exe");
        var named = WindowsProcessResolver.WithServices(host, [new ServiceMap.Service("DoSvc", "Delivery Optimization")]);

        Assert.Equal("Delivery Optimization", named.Name);
        Assert.Equal(@"C:\Windows\System32\svchost.exe#DoSvc", named.Key);
        Assert.Equal(host.Path, named.Path);
    }

    [Fact]
    public void Several_services_are_listed_and_counted()
    {
        var host = new AppIdentity("Host", @"C:\svchost.exe");
        var named = WindowsProcessResolver.WithServices(host,
            [new("B", "Beta"), new("A", "Alpha"), new("C", "Gamma")]);

        Assert.Equal("Host: Alpha, Beta +1", named.Name);
        Assert.Equal(@"C:\svchost.exe#A,B,C", named.Key);
    }

    [Fact]
    public void Without_services_the_identity_is_unchanged()
    {
        var host = new AppIdentity("Host", @"C:\svchost.exe");
        Assert.Same(host, WindowsProcessResolver.WithServices(host, []));
        Assert.Equal("Delivery Optimization#DoSvc", WindowsProcessResolver.WithServices(new AppIdentity("svchost", null),
            [new ServiceMap.Service("DoSvc", "Delivery Optimization")]).Key);
        Assert.Equal(@"C:\svchost.exe", host.Key);
    }

    [Fact]
    public void Service_hosts_of_the_real_machine_are_named_by_their_services()
    {
        var resolver = new WindowsProcessResolver();
        var hosts = System.Diagnostics.Process.GetProcessesByName("svchost")
            .Select(p => resolver.Resolve(p.Id)).Where(i => i.Service is not null).ToList();

        Assert.NotEmpty(hosts);
        Assert.All(hosts, h => Assert.Contains('#', h.Key));
        Assert.Null(resolver.Resolve(Environment.ProcessId).Service);
    }
}
