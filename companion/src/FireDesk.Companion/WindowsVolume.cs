using System.Diagnostics;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace FireDesk.Companion;

/// Default render device master volume and per-app sessions through Core Audio.
/// Polls every 250 ms and raises Changed only when the snapshot differs.
public sealed class WindowsVolume : IVolume, IDisposable
{
    readonly object gate = new();
    readonly Dictionary<uint, (string Key, string Name)> names = new();
    readonly PeriodicTimer timer = new(TimeSpan.FromMilliseconds(250));
    string last = "";

    public VolumeState Current { get; private set; } = VolumeState.None;
    public event Action? Changed;

    public WindowsVolume()
    {
        Poll();
        _ = Loop();
    }

    async Task Loop()
    {
        while (await timer.WaitForNextTickAsync()) Poll();
    }

    void Poll()
    {
        lock (gate)
        {
            try
            {
                var next = Read();
                var json = Protocol.Write(next);
                if (json == last) return;
                last = json;
                Current = next;
            }
            catch (Exception e) { Console.Error.WriteLine($"volume: {e.Message}"); return; }
        }
        Changed?.Invoke();
    }

    VolumeState Read()
    {
        using var en = new MMDeviceEnumerator();
        using var dev = en.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
        var ep = dev.AudioEndpointVolume;
        var master = new VolumeLevel(Math.Round(ep.MasterVolumeLevelScalar, 2), ep.Mute);
        var sessions = Sessions(dev);
        try
        {
            return new(master, AppGroups.From(sessions.Select(x =>
                new AppVolume(x.Key, x.Name, x.S.SimpleAudioVolume.Volume, x.S.SimpleAudioVolume.Mute))));
        }
        finally { foreach (var x in sessions) x.S.Dispose(); }
    }

    /// Sessions that are not expired and not System Sounds. The caller disposes them.
    List<(AudioSessionControl S, string Key, string Name)> Sessions(MMDevice dev)
    {
        var list = new List<(AudioSessionControl, string, string)>();
        var mgr = dev.AudioSessionManager;
        mgr.RefreshSessions();
        var all = mgr.Sessions;
        for (var i = 0; i < all.Count; i++)
        {
            var s = all[i];
            if (!s.IsSystemSoundsSession && s.State != AudioSessionState.AudioSessionStateExpired && App(s.GetProcessID) is { } app)
                list.Add((s, app.Key, app.Name));
            else s.Dispose();
        }
        return list;
    }

    /// Key and display name for a process ID, cached. Null if the process has exited.
    (string Key, string Name)? App(uint pid)
    {
        if (names.TryGetValue(pid, out var hit)) return hit;
        try
        {
            using var p = Process.GetProcessById((int)pid);
            var key = p.ProcessName.ToLowerInvariant();
            var name = key;
            // MainModule throws for elevated processes. The key is the fallback name.
            try { if (p.MainModule?.FileVersionInfo.FileDescription is { Length: > 0 } d) name = d; } catch (Exception) { }
            return names[pid] = (key, name);
        }
        catch (ArgumentException) { return null; }
    }

    public bool Set(string target, double level) =>
        Apply(target, ep => ep.MasterVolumeLevelScalar = (float)level, v => v.Volume = (float)level);

    public bool Mute(string target, bool muted) =>
        Apply(target, ep => ep.Mute = muted, v => v.Mute = muted);

    bool Apply(string target, Action<AudioEndpointVolume> master, Action<SimpleAudioVolume> app)
    {
        lock (gate)
        {
            try
            {
                using var en = new MMDeviceEnumerator();
                using var dev = en.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
                if (target == "master") { master(dev.AudioEndpointVolume); return true; }
                var sessions = Sessions(dev);
                try
                {
                    var hits = sessions.Where(x => x.Key == target).ToList();
                    foreach (var x in hits) app(x.S.SimpleAudioVolume);
                    return hits.Count > 0;
                }
                finally { foreach (var x in sessions) x.S.Dispose(); }
            }
            catch (Exception e) { Console.Error.WriteLine($"volume: {e.Message}"); return false; }
        }
    }

    public void Dispose() => timer.Dispose();
}
