using System.Text.Json;

namespace FireDesk.Companion;

/// Maps allowlisted action IDs to media calls. Anything else is an error.
public class ActionRouter(IMedia media)
{
    public async Task<string> Handle(string json)
    {
        ActionMsg? msg;
        try { msg = JsonSerializer.Deserialize<ActionMsg>(json, Protocol.Json); }
        catch (JsonException) { return Protocol.Write(new ErrorMsg(null, "bad message")); }
        if (msg is not { Type: "action" }) return Protocol.Write(new ErrorMsg(msg?.Req, "bad message"));

        Func<Task<bool>>? run = msg.Id switch
        {
            "media.playPause" => media.PlayPause,
            "media.next" => media.Next,
            "media.previous" => media.Previous,
            _ => null,
        };
        if (run is null) return Protocol.Write(new ErrorMsg(msg.Req, "unknown action"));
        return await run()
            ? Protocol.Write(new AckMsg(msg.Req))
            : Protocol.Write(new ErrorMsg(msg.Req, "no media session"));
    }
}
