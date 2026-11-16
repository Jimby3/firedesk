namespace FireDesk.Companion;

/// <param name="Status">"playing", "paused", "stopped", or "none".</param>
/// <param name="App">The Windows app ID of the player, for example "Spotify.exe" or "Chrome".</param>
public record MediaState(string? Title, string? Artist, string? Album, string Status, string? ArtKey, long PositionMs, long DurationMs,
    string? App = null)
{
    public static readonly MediaState None = new(null, null, null, "none", null, 0, 0);
}

public interface IMedia
{
    MediaState Current { get; }
    event Action? Changed;
    Task<bool> PlayPause();
    Task<bool> Next();
    Task<bool> Previous();
    byte[]? Art(string key);
}
