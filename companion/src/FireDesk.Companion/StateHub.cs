using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text;

namespace FireDesk.Companion;

/// Open tablet sockets. Sends state on connect and on every media change, routes actions.
public class StateHub
{
    const int MaxMessage = 16 * 1024;
    readonly IMedia media;
    readonly ActionRouter router;
    readonly ConcurrentDictionary<WebSocket, SemaphoreSlim> sockets = new();

    public StateHub(IMedia media, TimeSpan pingEvery)
    {
        this.media = media;
        router = new ActionRouter(media);
        media.Changed += () => _ = Broadcast(State());
        _ = Ping(pingEvery);
    }

    /// Lets the tablet notice a dead link that never closed.
    async Task Ping(TimeSpan every)
    {
        using var timer = new PeriodicTimer(every);
        while (await timer.WaitForNextTickAsync()) await Broadcast("""{"type":"ping"}""");
    }

    string State() => Protocol.Write(new StateMsg(media.Current));

    public async Task Serve(WebSocket ws, CancellationToken ct)
    {
        var gate = new SemaphoreSlim(1, 1);
        sockets[ws] = gate;
        try
        {
            await Send(ws, gate, State());
            while (await Receive(ws, ct) is { } text)
                await Send(ws, gate, await router.Handle(text));
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException) { }
        finally { sockets.TryRemove(ws, out _); }
    }

    async Task Broadcast(string text)
    {
        foreach (var (ws, gate) in sockets)
        {
            try { await Send(ws, gate, text); }
            catch (Exception) { sockets.TryRemove(ws, out _); }
        }
    }

    static async Task Send(WebSocket ws, SemaphoreSlim gate, string text)
    {
        await gate.WaitAsync();
        try { await ws.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, CancellationToken.None); }
        finally { gate.Release(); }
    }

    /// Returns null on close or on a message over the size cap.
    static async Task<string?> Receive(WebSocket ws, CancellationToken ct)
    {
        var buf = new byte[4096];
        using var mem = new MemoryStream();
        while (true)
        {
            var r = await ws.ReceiveAsync(buf, ct);
            if (r.MessageType == WebSocketMessageType.Close || mem.Length + r.Count > MaxMessage) return null;
            mem.Write(buf, 0, r.Count);
            if (r.EndOfMessage) return Encoding.UTF8.GetString(mem.ToArray());
        }
    }
}
