using System.IO.Pipes;
using System.Text.Json;
using System.Threading.Channels;
using Avalonia.Threading;
using DataGateNetLens.Core;
using DataGateNetLens.Platform.Windows;

namespace DataGateNetLens.App.Services;

/// <summary>Connection to the service. Reconnects when it goes away. Events arrive on the UI thread.</summary>
public sealed class ServiceClient
{
    private readonly Channel<ClientMessage> _requests = Channel.CreateBounded<ClientMessage>(
        new BoundedChannelOptions(50) { FullMode = BoundedChannelFullMode.DropOldest });

    public event Action<ServerMessage>? Received;
    public event Action? Disconnected;

    public void Send(ClientMessage request) => _requests.Writer.TryWrite(request);

    public async Task RunAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                await using var pipe = await ConnectAsync(token);
                if (pipe is not null)
                {
                    using var connection = CancellationTokenSource.CreateLinkedTokenSource(token);
                    var send = SendAsync(pipe, connection.Token);
                    var receive = ReceiveAsync(pipe, connection.Token);
                    var first = await Task.WhenAny(send, receive);
                    await connection.CancelAsync();
                    await first;
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                return;
            }
            catch (Exception e) when (e is IOException or TimeoutException or UnauthorizedAccessException
                or JsonException or OperationCanceledException)
            {
                // service is not running yet or restarted
            }

            Dispatcher.UIThread.Post(() => Disconnected?.Invoke());
            await Task.Delay(1000, CancellationToken.None);
        }
    }

    private static string PipeName => UserData.Demo ? Protocol.DemoPipeName : Protocol.PipeName;

    private static async Task<NamedPipeClientStream?> ConnectAsync(CancellationToken token)
    {
        if (OperatingSystem.IsWindows())
            return PipeFactory.Connect(PipeName);

        var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
        await pipe.ConnectAsync(2000, token);
        return pipe;
    }

    private async Task SendAsync(Stream pipe, CancellationToken token)
    {
        var writer = new StreamWriter(pipe) { AutoFlush = true };
        await foreach (var request in _requests.Reader.ReadAllAsync(token))
            await writer.WriteLineAsync(Protocol.Serialize(request).AsMemory(), token);
    }

    private async Task ReceiveAsync(Stream pipe, CancellationToken token)
    {
        using var reader = new StreamReader(pipe, leaveOpen: true);
        while (await reader.ReadLineAsync(token) is { } line)
        {
            if (Protocol.Deserialize<ServerMessage>(line) is { } message)
                Dispatcher.UIThread.Post(() => Received?.Invoke(message));
        }
    }
}
