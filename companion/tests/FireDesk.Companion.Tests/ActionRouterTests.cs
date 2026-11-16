using System.Text.Json;

namespace FireDesk.Companion.Tests;

public class ActionRouterTests
{
    readonly FakeMedia media = new();
    JsonElement Send(string json) => JsonDocument.Parse(new ActionRouter(media).Handle(json).Result).RootElement;

    [Fact]
    public void PlayPause_calls_media_and_acks()
    {
        var r = Send("""{"type":"action","id":"media.playPause","req":7}""");
        Assert.Equal("ack", r.GetProperty("type").GetString());
        Assert.Equal(7, r.GetProperty("req").GetInt32());
        Assert.Equal(1, media.PlayPauseCalls);
    }

    [Fact]
    public void Unknown_id_returns_error()
    {
        var r = Send("""{"type":"action","id":"system.shell","req":7}""");
        Assert.Equal("error", r.GetProperty("type").GetString());
        Assert.Equal(7, r.GetProperty("req").GetInt32());
        Assert.Equal(0, media.PlayPauseCalls + media.NextCalls + media.PreviousCalls);
    }

    [Fact]
    public void Malformed_json_returns_error()
    {
        var r = Send("not json");
        Assert.Equal("error", r.GetProperty("type").GetString());
        Assert.Equal(JsonValueKind.Null, r.GetProperty("req").ValueKind);
    }

    [Fact]
    public void Media_failure_returns_error()
    {
        media.Result = false;
        var r = Send("""{"type":"action","id":"media.playPause","req":7}""");
        Assert.Equal("error", r.GetProperty("type").GetString());
        Assert.Equal("no media session", r.GetProperty("message").GetString());
    }
}
