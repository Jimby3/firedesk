using System.Text.Json;

namespace FireDesk.Companion.Tests;

public class ActionRouterTests
{
    readonly FakeMedia media = new();
    readonly FakeVolume volume = new();
    JsonElement Send(string json) => JsonDocument.Parse(new ActionRouter(media, volume).Handle(json).Result).RootElement;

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

    [Theory]
    [InlineData(0.42, 0.42)]
    [InlineData(1.7, 1.0)]
    [InlineData(-0.2, 0.0)]
    public void Volume_set_clamps_to_0_1(double sent, double applied)
    {
        var r = Send($$"""{"type":"action","id":"volume.set","target":"master","value":{{sent.ToString(System.Globalization.CultureInfo.InvariantCulture)}},"req":3}""");
        Assert.Equal("ack", r.GetProperty("type").GetString());
        Assert.Equal("master", volume.LastTarget);
        Assert.Equal(applied, volume.LastLevel);
    }

    [Fact]
    public void Volume_mute_sets_flag()
    {
        var r = Send("""{"type":"action","id":"volume.mute","target":"spotify","value":1,"req":4}""");
        Assert.Equal("ack", r.GetProperty("type").GetString());
        Assert.True(volume.LastMuted);
        Send("""{"type":"action","id":"volume.mute","target":"spotify","value":0,"req":5}""");
        Assert.False(volume.LastMuted);
    }

    [Fact]
    public void Volume_unknown_app_returns_error()
    {
        var r = Send("""{"type":"action","id":"volume.set","target":"nope","value":0.5,"req":6}""");
        Assert.Equal("error", r.GetProperty("type").GetString());
        Assert.Equal("unknown app", r.GetProperty("message").GetString());
    }

    [Fact]
    public void Volume_missing_value_returns_error()
    {
        var r = Send("""{"type":"action","id":"volume.set","target":"master","req":7}""");
        Assert.Equal("bad value", r.GetProperty("message").GetString());
        Assert.Null(volume.LastLevel);
    }

    [Fact]
    public void Output_set_acks_a_known_output()
    {
        var r = Send("""{"type":"action","id":"output.set","target":"speaker","req":4}""");
        Assert.Equal("ack", r.GetProperty("type").GetString());
        Assert.Equal(4, r.GetProperty("req").GetInt32());
        Assert.Equal("speaker", volume.LastOutput);
    }

    [Fact]
    public void Output_set_rejects_an_unknown_output()
    {
        var r = Send("""{"type":"action","id":"output.set","target":"tv","req":4}""");
        Assert.Equal("error", r.GetProperty("type").GetString());
        Assert.Equal("unknown output", r.GetProperty("message").GetString());
    }

    [Fact]
    public void Output_set_needs_a_target()
    {
        var r = Send("""{"type":"action","id":"output.set","req":4}""");
        Assert.Equal("error", r.GetProperty("type").GetString());
        Assert.Equal("bad value", r.GetProperty("message").GetString());
        Assert.Null(volume.LastOutput);
    }
}
