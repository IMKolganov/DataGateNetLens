using DataGateNetLens.Platform.Windows;
using Xunit;

namespace DataGateNetLens.Tests;

public class PipeTests
{
    // The installed service runs as SYSTEM, so the UI gets in only through the rule for interactive users.
    [Fact]
    public async Task Interactive_user_can_talk_both_ways_without_any_other_rule()
    {
        if (!OperatingSystem.IsWindows())
            return;

        var name = $"DataGateNetLens.test.{Guid.NewGuid():N}";
        var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10)).Token;
        await using var server = PipeFactory.CreateServer(name, trustCurrentUser: false);
        var connected = server.WaitForConnectionAsync(timeout);
        await using var client = PipeFactory.Connect(name);
        Assert.NotNull(client);
        await connected;

        Assert.Equal("request", await Send(client, server, "request", timeout));
        Assert.Equal("reply", await Send(server, client, "reply", timeout));
    }

    private static async Task<string?> Send(Stream from, Stream to, string text, CancellationToken token)
    {
        var writer = new StreamWriter(from) { AutoFlush = true };
        var reading = new StreamReader(to).ReadLineAsync(token);
        await writer.WriteLineAsync(text.AsMemory(), token);
        return await reading;
    }
}
