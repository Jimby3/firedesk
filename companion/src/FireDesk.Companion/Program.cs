using FireDesk.Companion;

if (args.Contains("--probe"))
{
    var probe = await WindowsMedia.Create();
    probe.Changed += () => Console.WriteLine(Protocol.Write(probe.Current));
    Console.WriteLine(Protocol.Write(probe.Current));
    Console.ReadLine();
    return;
}

var app = WebApplication.CreateBuilder(args).Build();
app.Run();

public partial class Program;
