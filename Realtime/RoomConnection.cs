using System.Net.WebSockets;
using System.Text.Json;

namespace CodeTogether.Realtime;

public sealed class RoomConnection(WebSocket socket, string name)
{
    private readonly SemaphoreSlim _sendLock = new(1, 1);

    public string Id { get; } = Guid.NewGuid().ToString("N");
    public string Name { get; } = name;
    public WebSocket Socket { get; } = socket;

    public async Task SendAsync<T>(T message, CancellationToken cancellationToken = default)
    {
        if (Socket.State != WebSocketState.Open)
            return;

        var bytes = JsonSerializer.SerializeToUtf8Bytes(message);
        await _sendLock.WaitAsync(cancellationToken);
        try
        {
            if (Socket.State == WebSocketState.Open)
            {
                await Socket.SendAsync(
                    new ArraySegment<byte>(bytes),
                    WebSocketMessageType.Text,
                    endOfMessage: true,
                    cancellationToken: cancellationToken);
            }
        }
        finally
        {
            _sendLock.Release();
        }
    }
}
