using System.Text.Json;

namespace FireDesk.Companion;

public record ActionMsg(string Type, string Id, int? Req, string? Target = null, double? Value = null);
public record StateMsg(MediaState Media, VolumeState Volume) { public string Type => "state"; }
public record AckMsg(int? Req) { public string Type => "ack"; }
public record ErrorMsg(int? Req, string Message) { public string Type => "error"; }

public static class Protocol
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    public static string Write<T>(T msg) => JsonSerializer.Serialize(msg, Json);
}
