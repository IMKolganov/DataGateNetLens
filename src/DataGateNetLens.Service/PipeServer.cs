using System.Collections.Concurrent;
using System.IO.Pipes;
using System.Text.Json;
using System.Threading.Channels;
using DataGateNetLens.Core;
using DataGateNetLens.Platform.Windows;

namespace DataGateNetLens.Service;

/// <summary>Pushes live state to every connected UI and answers its requests.</summary>
public sealed class PipeServer(
    TrafficCollector collector,
    NetLensStore store,
    DeviceScanService scanner,
    ILogger<PipeServer> logger, PlanWatcher plan, string pipeName)
{
    private readonly ConcurrentDictionary<Guid, Channel<string>> _clients = new();

    public void Broadcast(ServerMessage message)
    {
        if (_clients.IsEmpty)
            return;

        var line = Protocol.Serialize(message);
        foreach (var client in _clients.Values)
            client.Writer.TryWrite(line);
    }

    public async Task RunAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            var pipe = OperatingSystem.IsWindows()
                ? PipeFactory.CreateServer(pipeName)
                : new NamedPipeServerStream(pipeName, PipeDirection.InOut,
                    NamedPipeServerStream.MaxAllowedServerInstances, PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous);

            try
            {
                await pipe.WaitForConnectionAsync(token);
            }
            catch
            {
                await pipe.DisposeAsync();
                throw;
            }

            _ = ServeAsync(pipe, token);
        }
    }

    private async Task ServeAsync(NamedPipeServerStream pipe, CancellationToken token)
    {
        var id = Guid.NewGuid();
        var outbox = Channel.CreateBounded<string>(
            new BoundedChannelOptions(20) { FullMode = BoundedChannelFullMode.DropOldest });
        _clients[id] = outbox;
        using var connection = CancellationTokenSource.CreateLinkedTokenSource(token);

        try
        {
            await using (pipe)
            {
                var send = SendAsync(pipe, outbox.Reader, connection.Token);
                var receive = ReceiveAsync(pipe, outbox.Writer, connection.Token);
                var first = await Task.WhenAny(send, receive);
                await connection.CancelAsync();
                await first;
            }
        }
        catch (Exception e) when (e is IOException or OperationCanceledException)
        {
            // client closed or service is stopping
        }
        catch (Exception e)
        {
            logger.LogError(e, "Failed to serve a client");
        }
        finally
        {
            _clients.TryRemove(id, out _);
        }
    }

    private static async Task SendAsync(Stream pipe, ChannelReader<string> outbox, CancellationToken token)
    {
        var writer = new StreamWriter(pipe) { AutoFlush = true };
        await foreach (var line in outbox.ReadAllAsync(token))
            await writer.WriteLineAsync(line.AsMemory(), token);
    }

    private async Task ReceiveAsync(Stream pipe, ChannelWriter<string> outbox, CancellationToken token)
    {
        using var reader = new StreamReader(pipe, leaveOpen: true);
        while (await reader.ReadLineAsync(token) is { } line)
        {
            // Requests come from an unprivileged process, so a malformed one is only ignored.
            ClientMessage? request;
            try
            {
                request = Protocol.Deserialize<ClientMessage>(line);
            }
            catch (JsonException)
            {
                continue;
            }

            if (request is not null && Handle(request, token) is { } reply)
                outbox.TryWrite(Protocol.Serialize(reply));
        }
    }

    private ServerMessage SettingsReply() => new(Settings: new ServiceSettings(store.RetentionDays, store.Plan));

    private ServerMessage? Handle(ClientMessage request, CancellationToken token)
    {
        switch (request.Kind)
        {
            case RequestKind.Report when request.Query is { } query:
                var range = Math.Clamp(query.RangeMinutes, 5, 31 * 24 * 60);
                var filters = query.Filters?.Where(f => f is not null).ToList();
                return new ServerMessage(Report: collector.Report(DateTimeOffset.Now,
                    query with { RangeMinutes = range, Filters = filters }));
            // What stood behind one point of the graph.
            case RequestKind.Moment when request.Query is { From: not null, To: not null } picked:
                // One minute more, because the per second graph reaches into the minute before the range.
                return new ServerMessage(Moment: store.Report(DateTimeOffset.Now, picked with
                {
                    RangeMinutes = Math.Clamp(picked.RangeMinutes, 5, 31 * 24 * 60) + 1,
                    Filters = picked.Filters?.Where(f => f is not null).ToList(),
                    Expanded = null,
                }));
            case RequestKind.Events:
                return new ServerMessage(Events: store.Events(request.ImportantOnly, request.Search));
            case RequestKind.MarkAllRead:
                store.MarkAllRead();
                return new ServerMessage(Events: store.Events(request.ImportantOnly, request.Search));
            case RequestKind.Devices:
                return new ServerMessage(Devices: scanner.Current());
            case RequestKind.Scan:
                _ = scanner.ScanAsync(token);
                return new ServerMessage(Devices: scanner.Current());
            case RequestKind.SetAutoScan:
                scanner.AutoScan = request.Enabled;
                return new ServerMessage(Devices: scanner.Current());
            case RequestKind.Settings:
                return SettingsReply();
            case RequestKind.SetRetention when request.Days > 0:
                store.RetentionDays = request.Days;
                store.Prune(DateTimeOffset.Now - TimeSpan.FromDays(store.KeptDays));
                return SettingsReply();
            case RequestKind.SetPlan when request.Plan is { } wanted && Enum.IsDefined(wanted.Period):
                store.Plan = wanted;
                plan.Invalidate();
                return SettingsReply();
            case RequestKind.Export when request.Query is { } export:
                return new ServerMessage(Export: store.Export(DateTimeOffset.Now,
                    export with
                    {
                        RangeMinutes = Math.Clamp(export.RangeMinutes, 5, NetLensStore.MaxRetentionDays * 24 * 60),
                        Filters = export.Filters?.Where(f => f is not null).ToList(),
                    }));
            case RequestKind.ClearHistory:
                store.ClearHistory();
                plan.Invalidate();
                return new ServerMessage(Events: []);
            default:
                return null;
        }
    }
}
