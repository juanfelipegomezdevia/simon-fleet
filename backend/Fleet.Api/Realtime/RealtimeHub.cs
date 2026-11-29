using System.Collections.Concurrent;
using System.Text.Json;
using Fleet.Domain.Auth;

namespace Fleet.Api.Realtime;

public sealed class RealtimeHub
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly ConcurrentDictionary<Guid, RealtimeConnection> _connections = new();

    public Guid Add(RealtimeConnection connection)
    {
        var id = Guid.NewGuid();
        _connections[id] = connection;
        return id;
    }

    public void Remove(Guid id) => _connections.TryRemove(id, out _);

    // messageFor decide qué ve cada rol; devolver null = ese rol no recibe nada
    public void Publish(Func<UserRole, object?> messageFor)
    {
        var cache = new Dictionary<UserRole, string?>();

        foreach (var connection in _connections.Values)
        {
            // Se serializa una vez por rol, no una vez por conexión
            if (!cache.TryGetValue(connection.Role, out var json))
            {
                var message = messageFor(connection.Role);
                json = message is null ? null : JsonSerializer.Serialize(message, Json);
                cache[connection.Role] = json;
            }

            if (json is not null)
                connection.Enqueue(json);
        }
    }
}