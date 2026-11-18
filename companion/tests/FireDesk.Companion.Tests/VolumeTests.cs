using NAudio.CoreAudioApi;

namespace FireDesk.Companion.Tests;

public class VolumeTests
{
    [Theory]
    [InlineData("Spotify.exe", "spotify")]
    [InlineData("Chrome", "chrome")]
    [InlineData("MSEdge", "msedge")]
    [InlineData("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify", "spotify")]
    [InlineData("vlc.EXE", "vlc")]
    [InlineData(null, null)]
    [InlineData("", null)]
    public void Key_normalizes_app_id(string? aumid, string? key) => Assert.Equal(key, AppMatch.Key(aumid));

    static readonly List<AppVolume> Apps = [new("chrome", "Google Chrome", 0.5, false), new("spotify", "Spotify", 0.8, false)];

    [Fact]
    public void Playing_matches_listed_app() => Assert.Equal("spotify", AppMatch.Playing("Spotify.exe", Apps));

    [Fact]
    public void Playing_is_null_without_match()
    {
        Assert.Null(AppMatch.Playing("308046B0AF4A39CB", Apps));
        Assert.Null(AppMatch.Playing(null, Apps));
    }

    [Fact]
    public void Groups_by_key_with_max_level_and_all_muted()
    {
        var apps = AppGroups.From([
            new("spotify", "Spotify", 0.3, true),
            new("chrome", "Google Chrome", 0.2, true),
            new("chrome", "Google Chrome", 0.754, false),
        ]);
        Assert.Equal(new[] { "chrome", "spotify" }, apps.Select(a => a.Key));
        Assert.Equal(0.75, apps[0].Level);
        Assert.False(apps[0].Muted);
        Assert.True(apps[1].Muted);
    }

    [Fact]
    public void Icon_is_png_for_an_exe()
    {
        var png = AppIcons.Png(@"C:\Windows\explorer.exe");
        Assert.NotNull(png);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png![..4]);
    }

    [Fact]
    public void Icon_is_null_for_a_missing_file() => Assert.Null(AppIcons.Png(@"C:\nope\missing.exe"));

    [Fact]
    public void PolicyConfig_sets_the_current_default_again()
    {
        using var en = new MMDeviceEnumerator();
        string Id() { using var d = en.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia); return d.ID; }
        var id = Id();
        Assert.True(PolicyConfig.SetDefault(id));
        Assert.Equal(id, Id());
    }
}
