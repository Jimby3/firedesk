using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace FireDesk.Companion.Tests;

public class ServerTests : IDisposable
{
    readonly FakeMedia media = new();
    readonly WebApplicationFactory<Program> factory;

    public ServerTests() => factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        b.ConfigureTestServices(s => s.AddSingleton<IMedia>(media)));

    public void Dispose() => factory.Dispose();

    async Task<WebSocket> Connect()
    {
        _ = factory.Server; // start the host
        return await factory.Server.CreateWebSocketClient().ConnectAsync(new Uri("ws://localhost/ws"), CancellationToken.None);
    }

    static async Task<JsonElement> Read(WebSocket ws)
    {
        using var cts = new CancellationTokenSource(5000);
        var buf = new byte[8192];
        var r = await ws.ReceiveAsync(buf, cts.Token);
        return JsonDocument.Parse(Encoding.UTF8.GetString(buf, 0, r.Count)).RootElement;
    }

    static Task Send(WebSocket ws, string text) =>
        ws.SendAsync(Encoding.UTF8.GetBytes(text), WebSocketMessageType.Text, true, CancellationToken.None);

    [Fact]
    public async Task Connect_sends_state_first()
    {
        var m = await Read(await Connect());
        Assert.Equal("state", m.GetProperty("type").GetString());
        Assert.Equal("Song", m.GetProperty("media").GetProperty("title").GetString());
    }

    [Fact]
    public async Task Change_broadcasts_state()
    {
        var ws = await Connect();
        await Read(ws);
        media.Current = media.Current with { Title = "New" };
        media.Raise();
        Assert.Equal("New", (await Read(ws)).GetProperty("media").GetProperty("title").GetString());
    }

    [Fact]
    public async Task Action_gets_ack()
    {
        var ws = await Connect();
        await Read(ws);
        await Send(ws, """{"type":"action","id":"media.playPause","req":1}""");
        var m = await Read(ws);
        Assert.Equal("ack", m.GetProperty("type").GetString());
        Assert.Equal(1, m.GetProperty("req").GetInt32());
    }

    [Fact]
    public async Task Bad_message_keeps_socket_open()
    {
        var ws = await Connect();
        await Read(ws);
        await Send(ws, "not json");
        Assert.Equal("error", (await Read(ws)).GetProperty("type").GetString());
        await Send(ws, """{"type":"action","id":"media.playPause","req":2}""");
        Assert.Equal("ack", (await Read(ws)).GetProperty("type").GetString());
    }

    [Fact]
    public async Task Art_returns_bytes_or_404()
    {
        var http = factory.CreateClient();
        var ok = await http.GetAsync("/art/abc123");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal("image/jpeg", ok.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync("/art/nope")).StatusCode);
    }
}
