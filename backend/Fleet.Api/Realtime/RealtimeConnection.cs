using System.Net.WebSockets;
using System.Text;
using System.Threading.Channels;
using Fleet.Domain.Auth;

namespace Fleet.Api.Realtime;

public sealed class RealtimeConnection(WebSocket socket, UserRole role)
{
    // Cola con tope: si el cliente es lento y se llena, se descarta lo más viejo
    private readonly Channel<string> _outbox = Channel.CreateBounded<string>(
        new BoundedChannelOptions(100)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true
        });

    public UserRole Role { get; } = role;

    public void Enqueue(string message) => _outbox.Writer.TryWrite(message);

    public void Complete() => _outbox.Writer.TryComplete();

    // Único lugar que escribe en el socket (un WebSocket no admite envíos simultáneos)
    public async Task RunSendLoopAsync(CancellationToken ct)
    {
        try
        {
            await foreach (var message in _outbox.Reader.ReadAllAsync(ct))
            {
                await socket.SendAsync(Encoding.UTF8.GetBytes(message),
                    WebSocketMessageType.Text, true, ct);
            }
        }
        catch (Exception e) when (e is OperationCanceledException or WebSocketException or ObjectDisposedException)
        {
            // Cliente desconectado o conexión vencida: la limpieza la hace quien recibe
        }
    }
}