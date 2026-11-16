namespace FireDesk.Companion.Tests;

public class FakeMedia : IMedia
{
    public MediaState Current { get; set; } = new("Song", "Artist", "Album", "playing", "abc123", 1000, 200000);
    public event Action? Changed;
    public bool Result = true;
    public int PlayPauseCalls, NextCalls, PreviousCalls;
    public Task<bool> PlayPause() { PlayPauseCalls++; return Task.FromResult(Result); }
    public Task<bool> Next() { NextCalls++; return Task.FromResult(Result); }
    public Task<bool> Previous() { PreviousCalls++; return Task.FromResult(Result); }
    public byte[]? Art(string key) => key == Current.ArtKey ? new byte[] { 0xFF, 0xD8 } : null;
    public void Raise() => Changed?.Invoke();
}
