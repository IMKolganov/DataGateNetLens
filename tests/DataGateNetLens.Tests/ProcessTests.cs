using System.Diagnostics;
using DataGateNetLens.Platform.Windows;
using Xunit;

namespace DataGateNetLens.Tests;

public class ProcessTests
{
    // Reads the real processes of this machine; this test run is one of them.
    [Fact]
    public void Load_of_the_test_run_itself_is_seen()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var sampler = new WindowsResourceSampler();
        sampler.Sample();

        var file = Path.GetTempFileName();
        try
        {
            var clock = Stopwatch.StartNew();
            var block = new byte[1 << 20];
            using (var stream = File.Create(file))
            {
                while (clock.ElapsedMilliseconds < 700)
                {
                    stream.Position = 0;
                    stream.Write(block);
                }
            }

            var processes = sampler.Sample().Processes!;
            var own = Assert.Single(processes, p =>
                string.Equals(p.Path, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase));

            Assert.True(own.Memory > 1 << 20, $"memory {own.Memory}");
            Assert.True(own.Cpu > 0, $"cpu {own.Cpu}");
            Assert.True(own.Write > 1 << 20, $"write {own.Write}");
            Assert.True(processes.Count > 10, $"programs {processes.Count}");
            Assert.True(processes.Sum(p => p.Cpu) <= 105, $"cpu total {processes.Sum(p => p.Cpu)}");
        }
        finally
        {
            File.Delete(file);
        }
    }
}
