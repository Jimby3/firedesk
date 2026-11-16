using FireDesk.Companion;

if (args.Contains("--probe"))
{
    var probe = await WindowsMedia.Create();
    probe.Changed += () => Console.WriteLine(Protocol.Write(probe.Current));
    Console.WriteLine(Protocol.Write(probe.Current));
    Console.ReadLine();
    return;
}

var builder = WebApplication.CreateBuilder(args);
// LAN interface only, never 0.0.0.0. Override with --urls.
if (builder.Configuration["urls"] is null) builder.WebHost.UseUrls("http://10.0.0.77:47800");
builder.Services.AddSingleton<IMedia>(_ => WindowsMedia.Create().GetAwaiter().GetResult());
builder.Services.AddSingleton<StateHub>();

var app = builder.Build();
var hub = app.Services.GetRequiredService<StateHub>();
app.UseWebSockets();
app.UseDefaultFiles();
app.UseStaticFiles();
app.Map("/ws", async ctx =>
{
    if (!ctx.WebSockets.IsWebSocketRequest) { ctx.Response.StatusCode = 400; return; }
    using var ws = await ctx.WebSockets.AcceptWebSocketAsync();
    await hub.Serve(ws, ctx.RequestAborted);
});
app.MapGet("/art/{key}", (string key, IMedia media) =>
    media.Art(key) is { } bytes ? Results.File(bytes, "image/jpeg") : Results.NotFound());
app.Run();

public partial class Program;
