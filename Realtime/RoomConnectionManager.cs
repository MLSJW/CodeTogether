using System.Collections.Concurrent;
using CodeTogether.Models;

namespace CodeTogether.Realtime;

public sealed class RoomConnectionManager
{
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, RoomConnection>> _rooms =
        new(StringComparer.OrdinalIgnoreCase);

    public async Task JoinAsync(CodeRoom room, RoomConnection connection, CancellationToken cancellationToken)
    {
        var connections = _rooms.GetOrAdd(
            room.Code,
            _ => new ConcurrentDictionary<string, RoomConnection>());

        connections[connection.Id] = connection;

        await connection.SendAsync(new
        {
            type = "joined",
            roomCode = room.Code,
            roomName = room.Name,
            language = room.Language,
            content = room.CodeContent,
            participants = GetNames(connections)
        }, cancellationToken);

        await BroadcastParticipantsAsync(room.Code, cancellationToken);
    }

    public async Task BroadcastCodeAsync(
        string roomCode,
        string senderId,
        string senderName,
        string content,
        CancellationToken cancellationToken)
    {
        if (!_rooms.TryGetValue(roomCode, out var connections))
            return;

        var message = new
        {
            type = "codeChanged",
            content,
            userName = senderName
        };

        var sends = connections.Values
            .Where(connection => connection.Id != senderId)
            .Select(connection => connection.SendAsync(message, cancellationToken));

        await Task.WhenAll(sends);
    }

    public async Task LeaveAsync(string roomCode, RoomConnection connection, CancellationToken cancellationToken)
    {
        if (!_rooms.TryGetValue(roomCode, out var connections))
            return;

        connections.TryRemove(connection.Id, out _);

        if (connections.IsEmpty)
        {
            _rooms.TryRemove(roomCode, out _);
            return;
        }

        await BroadcastParticipantsAsync(roomCode, cancellationToken);
    }

    private async Task BroadcastParticipantsAsync(string roomCode, CancellationToken cancellationToken)
    {
        if (!_rooms.TryGetValue(roomCode, out var connections))
            return;

        var message = new
        {
            type = "participants",
            participants = GetNames(connections)
        };

        await Task.WhenAll(connections.Values.Select(
            connection => connection.SendAsync(message, cancellationToken)));
    }

    private static string[] GetNames(ConcurrentDictionary<string, RoomConnection> connections) =>
        connections.Values.Select(connection => connection.Name).OrderBy(name => name).ToArray();
}
