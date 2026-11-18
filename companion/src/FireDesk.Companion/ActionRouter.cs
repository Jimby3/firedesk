using System.Text.Json;

namespace FireDesk.Companion;

/// Maps allowlisted action IDs to media and volume calls. Anything else is an error.
public class ActionRouter(IMedia media, IVolume volume)
{
    public async Task<string> Handle(string json)
    {
        ActionMsg? msg;
        try { msg = JsonSerializer.Deserialize<ActionMsg>(json, Protocol.Json); }
        catch (JsonException) { return Protocol.Write(new ErrorMsg(null, "bad message")); }
        if (msg is not { Type: "action" }) return Protocol.Write(new ErrorMsg(msg?.Req, "bad message"));

        if (msg.Id is "volume.set" or "volume.mute")
        {
            if (msg.Target is not { Length: > 0 } target || msg.Value is not { } value || !double.IsFinite(value))
                return Protocol.Write(new ErrorMsg(msg.Req, "bad value"));
            var ok = msg.Id == "volume.set" ? volume.Set(target, Math.Clamp(value, 0, 1)) : volume.Mute(target, value != 0);
            return ok ? Protocol.Write(new AckMsg(msg.Req)) : Protocol.Write(new ErrorMsg(msg.Req, "unknown app"));
        }

        if (msg.Id == "output.set")
        {
            if (msg.Target is not { Length: > 0 } key) return Protocol.Write(new ErrorMsg(msg.Req, "bad value"));
            return volume.SetOutput(key) ? Protocol.Write(new AckMsg(msg.Req)) : Protocol.Write(new ErrorMsg(msg.Req, "unknown output"));
        }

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
