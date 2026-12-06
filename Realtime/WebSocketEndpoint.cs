using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using CodeTogether.Services;

namespace CodeTogether.Realtime;

public static class WebSocketEndpoint
{
    private const int MaxMessageLength = 120_000;

    public static void MapCodeWebSocket(this WebApplication app)
    {
        app.MapGet("/ws", HandleAsync);
    }

    private static async Task HandleAsync(
        HttpContext context,
        RoomService rooms,
        RoomConnectionManager connections)
    {
        if (!context.WebSockets.IsWebSocketRequest)
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsync("Для этого адреса требуется WebSocket-подключение.");
            return;
        }

        var roomCode = context.Request.Query["room"].ToString().Trim().ToUpperInvariant();
        var userName = NormalizeUserName(context.Request.Query["name"].ToString());
        var room = await rooms.GetByCodeAsync(roomCode);

        if (room is null)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        using var socket = await context.WebSockets.AcceptWebSocketAsync();
        var connection = new RoomConnection(socket, userName);
        var cancellationToken = context.RequestAborted;

        try
        {
            await connections.JoinAsync(room, connection, cancellationToken);

            while (socket.State == WebSocketState.Open && !cancellationToken.IsCancellationRequested)
            {
                var message = await ReceiveMessageAsync(socket, cancellationToken);
                if (message is null)
                    break;

                if (!string.Equals(message.Type, "edit", StringComparison.OrdinalIgnoreCase) ||
                    message.Content is null || message.Content.Length > MaxMessageLength)
                {
                    continue;
                }

                var saved = await rooms.SaveCodeAsync(room.Code, message.Content);
                if (!saved)
                    continue;

                await connection.SendAsync(new { type = "saved" }, cancellationToken);
                await connections.BroadcastCodeAsync(
                    room.Code,
                    connection.Id,
                    connection.Name,
                    message.Content,
                    cancellationToken);
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (WebSocketException)
        {
        }
        finally
        {
            await connections.LeaveAsync(room.Code, connection, CancellationToken.None);

            if (socket.State == WebSocketState.Open || socket.State == WebSocketState.CloseReceived)
            {
                try
                {
                    await socket.CloseAsync(
                        WebSocketCloseStatus.NormalClosure,
                        "Соединение закрыто",
                        CancellationToken.None);
                }
                catch (WebSocketException)
                {
                }
            }
        }
    }

    private static async Task<ClientMessage?> ReceiveMessageAsync(
        WebSocket socket,
        CancellationToken cancellationToken)
    {
        var buffer = new byte[4096];
        using var stream = new MemoryStream();

        while (true)
        {
            var result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);

            if (result.MessageType == WebSocketMessageType.Close)
                return null;

            if (result.MessageType != WebSocketMessageType.Text)
                return null;

            stream.Write(buffer, 0, result.Count);
            if (stream.Length > MaxMessageLength)
                return null;

            if (result.EndOfMessage)
                break;
        }

        var json = Encoding.UTF8.GetString(stream.ToArray());
        return JsonSerializer.Deserialize<ClientMessage>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
    }

    private static string NormalizeUserName(string value)
    {
        var name = new string((value ?? string.Empty)
            .Where(character => !char.IsControl(character))
            .Take(24)
            .ToArray())
            .Trim();

        return string.IsNullOrWhiteSpace(name) ? "Гость" : name;
    }

    private sealed record ClientMessage(string? Type, string? Content);
}
