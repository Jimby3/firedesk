namespace FireDesk.Companion;

public record VolumeLevel(double Level, bool Muted);

/// One app: every audio session of one process exe name. Key is the lowercase exe name without ".exe".
public record AppVolume(string Key, string Name, double Level, bool Muted);

/// Playing is the key of the app that plays the current media, or null.
public record VolumeState(VolumeLevel Master, IReadOnlyList<AppVolume> Apps, string? Playing = null)
{
    public static readonly VolumeState None = new(new(0, false), []);
}

public interface IVolume
{
    VolumeState Current { get; }
    event Action? Changed;
    /// target is "master" or an app key. level is 0..1. Returns false if the app is not found or Core Audio fails.
    bool Set(string target, double level);
    bool Mute(string target, bool muted);
    /// PNG of the app's exe icon, or null if the app is unknown or its icon cannot be read.
    byte[]? Icon(string key);
}

public static class AppMatch
{
    /// "Spotify.exe" -> "spotify", "SpotifyAB.SpotifyMusic_x!Spotify" -> "spotify", "Chrome" -> "chrome".
    public static string? Key(string? aumid)
    {
        if (string.IsNullOrWhiteSpace(aumid)) return null;
        var s = aumid[(aumid.LastIndexOf('!') + 1)..];
        if (s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) s = s[..^4];
        return s.ToLowerInvariant();
    }

    /// The listed app that plays the media, or null. No fallback.
    public static string? Playing(string? aumid, IReadOnlyList<AppVolume> apps) =>
        Key(aumid) is { } k && apps.Any(a => a.Key == k) ? k : null;
}

public static class AppGroups
{
    /// One row per key, sorted by key. Level = max of the group, rounded to 0.01. Muted = every session muted.
    public static List<AppVolume> From(IEnumerable<AppVolume> sessions) =>
        sessions.GroupBy(s => s.Key).OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => new AppVolume(g.Key, g.First().Name, Math.Round(g.Max(s => s.Level), 2), g.All(s => s.Muted)))
            .ToList();
}
