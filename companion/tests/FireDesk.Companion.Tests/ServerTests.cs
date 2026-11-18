using System.Net;
using System.Net.Http.Json;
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
    readonly FakeVolume volume = new();
    readonly string config = Path.Combine(Path.GetTempPath(), $"fd-{Guid.NewGuid():N}.json");
    readonly WebApplicationFactory<Program> factory;
    readonly string cookie;

    public ServerTests() : this(10.0) { }

    ServerTests(double pingSeconds)
    {
        factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b =>
        {
            b.UseSetting("FireDesk:ConfigPath", config);
            b.UseSetting("FireDesk:PingSeconds", pingSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture));
            b.ConfigureTestServices(s => { s.AddSingleton<IMedia>(media); s.AddSingleton<IVolume>(volume); });
        });
        var pairing = factory.Services.GetRequiredService<Pairing>();
        var res = Pair(pairing.Code).Result;
        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
        cookie = res.Headers.GetValues("Set-Cookie").Single().Split(';')[0];
    }

    public void Dispose() { factory.Dispose(); File.Delete(config); }

    Task<HttpResponseMessage> Pair(string code, string? origin = null)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, "/pair") { Content = JsonContent.Create(new { code }) };
        if (origin != null) req.Headers.Add("Origin", origin);
        return factory.CreateClient().SendAsync(req);
    }

    HttpClient Http(bool paired = true)
    {
        var http = factory.CreateClient();
        if (paired) http.DefaultRequestHeaders.Add("Cookie", cookie);
        return http;
    }

    async Task<WebSocket> Connect(bool paired = true)
    {
        var client = factory.Server.CreateWebSocketClient();
        if (paired) client.ConfigureRequest = r => r.Headers["Cookie"] = cookie;
        return await client.ConnectAsync(new Uri("ws://localhost/ws"), CancellationToken.None);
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
        var http = Http();
        var ok = await http.GetAsync("/art/abc123");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal("image/jpeg", ok.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync("/art/nope")).StatusCode);
    }

    [Fact]
    public async Task Icon_returns_png_or_404_and_needs_pairing()
    {
        var ok = await Http().GetAsync("/icon/spotify");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        Assert.Equal("image/png", ok.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.NotFound, (await Http().GetAsync("/icon/nope")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Http(paired: false).GetAsync("/icon/spotify")).StatusCode);
    }

    [Fact]
    public async Task Unpaired_ws_closes_4401()
    {
        var ws = await Connect(paired: false);
        using var cts = new CancellationTokenSource(5000);
        var r = await ws.ReceiveAsync(new byte[1024], cts.Token);
        Assert.Equal(WebSocketMessageType.Close, r.MessageType);
        Assert.Equal(4401, (int)ws.CloseStatus!);
    }

    [Fact]
    public async Task Unpaired_art_401() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await Http(paired: false).GetAsync("/art/abc123")).StatusCode);

    [Fact]
    public async Task Pair_wrong_code_403()
    {
        var code = factory.Services.GetRequiredService<Pairing>().Code;
        Assert.Equal(HttpStatusCode.Forbidden, (await Pair(code == "000000" ? "111111" : "000000")).StatusCode);
    }

    [Fact]
    public async Task Foreign_origin_rejected()
    {
        var code = factory.Services.GetRequiredService<Pairing>().Code;
        Assert.Equal(HttpStatusCode.Forbidden, (await Pair(code, "http://evil")).StatusCode);
    }

    [Fact]
    public async Task Ping_every_interval()
    {
        using var fast = new ServerTests(0.1);
        var ws = await fast.Connect();
        Assert.Equal("state", (await Read(ws)).GetProperty("type").GetString());
        Assert.Equal("ping", (await Read(ws)).GetProperty("type").GetString());
    }

    [Fact]
    public async Task State_has_volume_and_playing_app()
    {
        media.Current = media.Current with { App = "Spotify.exe" };
        var v = (await Read(await Connect())).GetProperty("volume");
        Assert.Equal(0.5, v.GetProperty("master").GetProperty("level").GetDouble());
        Assert.Equal("spotify", v.GetProperty("apps")[0].GetProperty("key").GetString());
        Assert.Equal("spotify", v.GetProperty("playing").GetString());
    }

    [Fact]
    public async Task Volume_change_broadcasts_state()
    {
        var ws = await Connect();
        await Read(ws);
        volume.Current = volume.Current with { Master = new(0.9, true) };
        volume.Raise();
        var master = (await Read(ws)).GetProperty("volume").GetProperty("master");
        Assert.Equal(0.9, master.GetProperty("level").GetDouble());
        Assert.True(master.GetProperty("muted").GetBoolean());
    }
}
