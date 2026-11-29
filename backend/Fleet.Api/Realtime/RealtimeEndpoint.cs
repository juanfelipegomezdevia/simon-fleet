using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Fleet.Domain.Auth;

namespace Fleet.Api.Realtime;

public static class RealtimeEndpoint
{
    private static readonly TimeSpan AuthTimeout = TimeSpan.FromSeconds(5);

    public static void MapRealtime(this IEndpointRouteBuilder app) => app.Map("/ws", HandleAsync);

    private static async Task HandleAsync(HttpContext ctx, IJwtService jwt, RealtimeHub hub)
    {
        if (!ctx.WebSockets.IsWebSocketRequest)
        {
            ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
            return;
        }

        using var socket = await ctx.WebSockets.AcceptWebSocketAsync();

        // 1. El primer mensaje debe traer un token válido
        var principal = await AuthenticateAsync(socket, jwt, ctx.RequestAborted);
        if (principal is null)
        {
            await CloseAsync(socket, WebSocketCloseStatus.PolicyViolation, "no autorizado");
            return;
        }

        await socket.SendAsync(
            Encoding.UTF8.GetBytes($"{{\"type\":\"ready\",\"role\":\"{principal.Role}\"}}"),
            WebSocketMessageType.Text, true, ctx.RequestAborted);

        // 2. La conexión vive como máximo hasta que venza su token
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(ctx.RequestAborted);
        var remaining = principal.ExpiresAt - DateTimeOffset.UtcNow;
        lifetime.CancelAfter(remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero);

        var connection = new RealtimeConnection(socket, principal.Role);
        var id = hub.Add(connection);
        var sendTask = connection.RunSendLoopAsync(lifetime.Token);

        try
        {
            await ReceiveUntilClosedAsync(socket, lifetime.Token);
        }
        catch (Exception e) when (e is OperationCanceledException or WebSocketException)
        {
            // Desconexión abrupta o token vencido
        }
        finally
        {
            hub.Remove(id);
            connection.Complete();
        }

        await sendTask;

        var expired = lifetime.IsCancellationRequested && !ctx.RequestAborted.IsCancellationRequested;
        await CloseAsync(socket,
            expired ? WebSocketCloseStatus.PolicyViolation : WebSocketCloseStatus.NormalClosure,
            expired ? "token expirado" : "adiós");
    }

    private static async Task<JwtPrincipal?> AuthenticateAsync(WebSocket socket, IJwtService jwt, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(AuthTimeout);

        var buffer = new byte[4096];
        try
        {
            var result = await socket.ReceiveAsync(buffer, timeout.Token);

            // Solo texto, y completo en un único fragmento
            if (result.MessageType != WebSocketMessageType.Text || !result.EndOfMessage)
                return null;

            using var doc = JsonDocument.Parse(buffer.AsMemory(0, result.Count));
            var root = doc.RootElement;

            if (root.GetProperty("type").GetString() != "auth")
                return null;

            var validation = jwt.Validate(root.GetProperty("token").GetString());
            return validation.IsValid ? validation.Principal : null;
        }
        catch (Exception e) when (e is OperationCanceledException or WebSocketException
                                      or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return null;
        }
    }

    // Los mensajes del cliente se ignoran, pero hay que seguir leyendo para detectar el cierre
    private static async Task ReceiveUntilClosedAsync(WebSocket socket, CancellationToken ct)
    {
        var buffer = new byte[1024];
        while (socket.State == WebSocketState.Open)
        {
            var result = await socket.ReceiveAsync(buffer, ct);
            if (result.MessageType == WebSocketMessageType.Close)
                return;
        }
    }

    private static async Task CloseAsync(WebSocket socket, WebSocketCloseStatus status, string reason)
    {
        if (socket.State is not (WebSocketState.Open or WebSocketState.CloseReceived))
            return;

        try { await socket.CloseOutputAsync(status, reason, CancellationToken.None); }
        catch (WebSocketException) { }
    }
}