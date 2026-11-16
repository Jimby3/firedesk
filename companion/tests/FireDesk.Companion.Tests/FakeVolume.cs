namespace FireDesk.Companion.Tests;

public class FakeVolume : IVolume
{
    public VolumeState Current { get; set; } = new(new(0.5, false), [new("spotify", "Spotify", 0.8, false)]);
    public event Action? Changed;
    public string? LastTarget;
    public double? LastLevel;
    public bool? LastMuted;
    bool Known(string target) => target == "master" || Current.Apps.Any(a => a.Key == target);
    public bool Set(string target, double level) { LastTarget = target; LastLevel = level; return Known(target); }
    public bool Mute(string target, bool muted) { LastTarget = target; LastMuted = muted; return Known(target); }
    public void Raise() => Changed?.Invoke();
}
