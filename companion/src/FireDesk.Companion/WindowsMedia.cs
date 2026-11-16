using System.Security.Cryptography;
using Windows.Media.Control;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using Status = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace FireDesk.Companion;

/// Windows media sessions (Spotify, browsers) through GSMTC. Follows the current session.
public sealed class WindowsMedia : IMedia, IDisposable
{
    readonly GlobalSystemMediaTransportControlsSessionManager manager;
    readonly SemaphoreSlim gate = new(1, 1);
    Session? session;
    byte[]? art;
    string? artKey;

    public MediaState Current { get; private set; } = MediaState.None;
    public event Action? Changed;

    WindowsMedia(GlobalSystemMediaTransportControlsSessionManager m) => manager = m;

    public static async Task<WindowsMedia> Create()
    {
        var media = new WindowsMedia(await GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
        media.manager.CurrentSessionChanged += (_, _) => _ = media.Follow();
        await media.Follow();
        return media;
    }

    async Task Follow()
    {
        var next = manager.GetCurrentSession();
        if (next != session)
        {
            if (session != null)
            {
                session.MediaPropertiesChanged -= OnMedia;
                session.PlaybackInfoChanged -= OnPlayback;
                session.TimelinePropertiesChanged -= OnTimeline;
            }
            session = next;
            if (session != null)
            {
                session.MediaPropertiesChanged += OnMedia;
                session.PlaybackInfoChanged += OnPlayback;
                session.TimelinePropertiesChanged += OnTimeline;
            }
        }
        await Rebuild(readArt: true);
    }

    void OnMedia(Session s, MediaPropertiesChangedEventArgs e) => _ = Rebuild(readArt: true);
    void OnPlayback(Session s, PlaybackInfoChangedEventArgs e) => _ = Rebuild(readArt: false);
    void OnTimeline(Session s, TimelinePropertiesChangedEventArgs e) => _ = Rebuild(readArt: false);

    async Task Rebuild(bool readArt)
    {
        await gate.WaitAsync();
        try
        {
            var s = session;
            if (s == null) { Current = MediaState.None; art = null; artKey = null; }
            else
            {
                var props = await s.TryGetMediaPropertiesAsync();
                if (readArt) (art, artKey) = await ReadArt(props.Thumbnail);
                var tl = s.GetTimelineProperties();
                var status = s.GetPlaybackInfo().PlaybackStatus switch
                {
                    Status.Playing => "playing",
                    Status.Paused => "paused",
                    _ => "stopped",
                };
                var pos = tl.Position;
                // Position is the last reported value; add time since that report while playing.
                if (status == "playing") pos += DateTimeOffset.Now - tl.LastUpdatedTime;
                var dur = tl.EndTime - tl.StartTime;
                Current = new(props.Title, props.Artist, props.AlbumTitle, status, artKey,
                    (long)Math.Clamp(pos.TotalMilliseconds, 0, Math.Max(0, dur.TotalMilliseconds)),
                    (long)dur.TotalMilliseconds);
            }
        }
        catch (Exception e) { Console.Error.WriteLine($"media: {e.Message}"); }
        finally { gate.Release(); }
        Changed?.Invoke();
    }

    static async Task<(byte[]?, string?)> ReadArt(Windows.Storage.Streams.IRandomAccessStreamReference? thumb)
    {
        if (thumb == null) return (null, null);
        using var stream = (await thumb.OpenReadAsync()).AsStreamForRead();
        using var mem = new MemoryStream();
        await stream.CopyToAsync(mem);
        var bytes = mem.ToArray();
        return bytes.Length == 0 ? (null, null) : (bytes, Convert.ToHexString(SHA1.HashData(bytes))[..12].ToLowerInvariant());
    }

    public Task<bool> PlayPause() => Run(s => s.TryTogglePlayPauseAsync().AsTask());
    public Task<bool> Next() => Run(s => s.TrySkipNextAsync().AsTask());
    public Task<bool> Previous() => Run(s => s.TrySkipPreviousAsync().AsTask());
    Task<bool> Run(Func<Session, Task<bool>> f) => session is { } s ? f(s) : Task.FromResult(false);

    public byte[]? Art(string key) => key == artKey ? art : null;

    public void Dispose() => gate.Dispose();
}
