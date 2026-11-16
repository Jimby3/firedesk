using FireDesk.Companion;

public class YouTubeArtTests
{
    [Fact]
    public void Finds_first_video_id() =>
        Assert.Equal("dQw4w9WgXcQ", YouTubeArt.FindVideoId("""x{"videoId":"dQw4w9WgXcQ","a":1}{"videoId":"aaaaaaaaaaa"}"""));

    [Fact]
    public void No_video_id_is_null() => Assert.Null(YouTubeArt.FindVideoId("<html>consent</html>"));
}
