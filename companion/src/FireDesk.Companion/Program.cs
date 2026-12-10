using FireDesk.Companion;

if (args.Contains("--probe"))
{
    var probe = await WindowsMedia.Create();
    using var vol = new WindowsVolume();
    void Print(object o) => Console.WriteLine($"{DateTime.Now:HH:mm:ss.fff} {Protocol.Write(o)}");
    probe.Changed += () => Print(probe.Current);
    vol.Changed += () => Print(vol.Current);
    Print(probe.Current);
    Print(vol.Current);
    Console.ReadLine();
    return;
}

var builder = WebApplication.CreateBuilder(args);
// LAN interface only, never 0.0.0.0. Override with --urls.
const string LanIp = "10.0.0.221";
var lan = builder.Configuration["urls"] is null;
if (lan) builder.WebHost.UseUrls($"http://{LanIp}:47800");
builder.Services.AddSingleton<IMedia>(_ => WindowsMedia.Create().GetAwaiter().GetResult());
builder.Services.AddSingleton<IVolume, WindowsVolume>();
builder.Services.AddSingleton(sp => new StateHub(sp.GetRequiredService<IMedia>(), sp.GetRequiredService<IVolume>(),
    TimeSpan.FromSeconds(builder.Configuration.GetValue("FireDesk:PingSeconds", 10.0))));
builder.Services.AddSingleton(new Pairing(builder.Configuration["FireDesk:ConfigPath"] ?? Pairing.DefaultPath, TimeProvider.System));

var app = builder.Build();
var hub = app.Services.GetRequiredService<StateHub>();
var pairing = app.Services.GetRequiredService<Pairing>();
const string Cookie = "fd_token";
bool Paired(HttpContext c) => pairing.IsValid(c.Request.Cookies[Cookie]);
// Blocks other web pages from driving the companion through the tablet's browser.
bool SameOrigin(HttpContext c) => c.Request.Headers.Origin is not [{ } o]
    || Uri.TryCreate(o, UriKind.Absolute, out var u) && u.Authority == c.Request.Host.Value;
app.UseWebSockets();
app.UseDefaultFiles();
app.UseStaticFiles();
app.Map("/ws", async ctx =>
{
    if (!ctx.WebSockets.IsWebSocketRequest) { ctx.Response.StatusCode = 400; return; }
    if (!SameOrigin(ctx)) { ctx.Response.StatusCode = 403; return; }
    using var ws = await ctx.WebSockets.AcceptWebSocketAsync();
    if (!Paired(ctx)) { await ws.CloseAsync((System.Net.WebSockets.WebSocketCloseStatus)4401, "unpaired", ctx.RequestAborted); return; }
    await hub.Serve(ws, ctx.RequestAborted);
});
app.MapGet("/art/{key}", (string key, IMedia media, HttpContext ctx) =>
    !Paired(ctx) ? Results.Unauthorized()
    : media.Art(key) is { } bytes ? Results.File(bytes, "image/jpeg") : Results.NotFound());
app.MapGet("/icon/{key}", (string key, IVolume volume, HttpContext ctx) =>
{
    if (!Paired(ctx)) return Results.Unauthorized();
    if (volume.Icon(key) is not { } png) return Results.NotFound();
    ctx.Response.Headers.CacheControl = "private, max-age=86400";
    return Results.File(png, "image/png");
});
app.MapPost("/pair", (PairRequest body, HttpContext ctx) =>
{
    if (!SameOrigin(ctx)) return Results.StatusCode(403);
    if (pairing.TryPair(body.Code) is not { } token) return Results.Json(new { message = "wrong code" }, statusCode: 403);
    ctx.Response.Cookies.Append(Cookie, token, new CookieOptions
    {
        HttpOnly = true, SameSite = SameSiteMode.Strict, MaxAge = TimeSpan.FromDays(3650), Path = "/",
    });
    return Results.NoContent();
});
// At sign-in, Wi-Fi may not have its DHCP address yet. A failed bind ends this windowless app with no message.
for (var i = 0; lan && i < 120 && !System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
    .Any(n => n.GetIPProperties().UnicastAddresses.Any(a => a.Address.ToString() == LanIp)); i++)
    await Task.Delay(TimeSpan.FromSeconds(1));
await app.StartAsync();
using var exitSignal = new ManualResetEventSlim();
var tray = new Thread(() =>
{
    System.Windows.Forms.Application.EnableVisualStyles();
    System.Windows.Forms.Application.Run(new TrayContext(pairing, exitSignal));
});
tray.SetApartmentState(ApartmentState.STA);
tray.Start();
exitSignal.Wait();
await app.StopAsync();

public partial class Program;
record PairRequest(string? Code);
