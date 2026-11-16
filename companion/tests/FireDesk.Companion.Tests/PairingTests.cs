using Microsoft.Extensions.Time.Testing;

namespace FireDesk.Companion.Tests;

public class PairingTests : IDisposable
{
    readonly string path = Path.Combine(Path.GetTempPath(), $"fd-{Guid.NewGuid():N}.json");
    readonly FakeTimeProvider clock = new();
    public void Dispose() => File.Delete(path);

    [Fact]
    public void Right_code_returns_token_and_persists_hash()
    {
        var p = new Pairing(path, clock);
        var token = p.TryPair(p.Code);
        Assert.NotNull(token);
        Assert.True(p.IsValid(token));
        Assert.True(new Pairing(path, clock).IsValid(token));
        Assert.DoesNotContain(token!, File.ReadAllText(path));
    }

    [Fact]
    public void Wrong_code_returns_null()
    {
        var p = new Pairing(path, clock);
        Assert.Null(p.TryPair(p.Code == "000000" ? "111111" : "000000"));
    }

    [Fact]
    public void Five_misses_rotate_code()
    {
        var p = new Pairing(path, clock);
        var first = p.Code;
        var wrong = first == "000000" ? "111111" : "000000";
        for (var i = 0; i < 4; i++) p.TryPair(wrong);
        Assert.Equal(first, p.Code);
        p.TryPair(wrong);
        Assert.NotEqual(first, p.Code);
    }

    [Fact]
    public void Code_expires_after_10_minutes()
    {
        var p = new Pairing(path, clock);
        var code = p.Code;
        clock.Advance(TimeSpan.FromMinutes(10) + TimeSpan.FromSeconds(1));
        Assert.Null(p.TryPair(code));
    }

    [Fact]
    public void Unknown_token_invalid()
    {
        var p = new Pairing(path, clock);
        Assert.False(p.IsValid("x"));
        Assert.False(p.IsValid(null));
    }
}
