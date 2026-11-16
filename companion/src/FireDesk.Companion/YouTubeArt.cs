using System.Text.RegularExpressions;

namespace FireDesk.Companion;

/// Browsers give Windows tiny video thumbnails (150x83). This finds the full-size one on YouTube.
public static partial class YouTubeArt
{
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(5) };

    [GeneratedRegex("\"videoId\":\"([\\w-]{11})\"")]
    private static partial Regex VideoId();

    // shortcut: takes the first search hit and scrapes the results page; use the YouTube Data API if hits are wrong or the page changes.
    public static string? FindVideoId(string html) => VideoId().Match(html) is { Success: true } m ? m.Groups[1].Value : null;

    /// The largest thumbnail of the first YouTube hit for title and channel, or null.
    public static async Task<byte[]?> Find(string title, string? channel)
    {
        try
        {
            var q = Uri.EscapeDataString($"{title} {channel}".Trim());
            if (FindVideoId(await http.GetStringAsync($"https://www.youtube.com/results?search_query={q}")) is not { } id) return null;
            foreach (var name in new[] { "maxresdefault", "hqdefault" })
            {
                using var res = await http.GetAsync($"https://i.ytimg.com/vi/{id}/{name}.jpg");
                if (res.IsSuccessStatusCode) return await res.Content.ReadAsByteArrayAsync();
            }
        }
        catch (Exception e) { Console.Error.WriteLine($"youtube art: {e.Message}"); }
        return null;
    }
}
