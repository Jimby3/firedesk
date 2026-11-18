using System.Diagnostics;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace FireDesk.Companion;

/// Default render device master volume and per-app sessions through Core Audio.
/// Polls every 250 ms and raises Changed only when the snapshot differs.
public sealed class WindowsVolume : IVolume, IMMNotificationClient, IDisposable
{
    readonly object gate = new();
    // One enumerator and device for the process. New ones every poll leaked native memory.
    readonly MMDeviceEnumerator en = new();
    MMDevice? dev;
    volatile bool stale;
    volatile bool newSession;
    // Matched outputs, rebuilt when a device is added, removed, or changes state.
    volatile bool outsStale = true;
    List<(string Key, string Name, string Id)> outs = [];
    readonly Dictionary<uint, (string Key, string Name)> names = new();
    // Key -> exe path, and key -> icon PNG (null cached too). Both live for the process.
    readonly Dictionary<string, string> exes = new();
    readonly Dictionary<string, byte[]?> icons = new();
    readonly PeriodicTimer timer = new(TimeSpan.FromMilliseconds(250));
    string last = "";

    public VolumeState Current { get; private set; } = VolumeState.None;
    public event Action? Changed;

    public WindowsVolume()
    {
        en.RegisterEndpointNotificationCallback(this);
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
            catch (Exception e) { Console.Error.WriteLine($"volume: {e.Message}"); stale = true; return; }
        }
        Changed?.Invoke();
    }

    /// The default render device, reopened after the default changes or a call fails. Call under gate.
    MMDevice Device()
    {
        if (stale || dev == null)
        {
            stale = false;
            dev?.Dispose();
            dev = en.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            dev.AudioSessionManager.OnSessionCreated += (_, _) => newSession = true;
        }
        return dev;
    }

    VolumeState Read()
    {
        var dev = Device();
        var ep = dev.AudioEndpointVolume;
        var master = new VolumeLevel(Math.Round(ep.MasterVolumeLevelScalar, 2), ep.Mute);
        // Before Sessions: a throw here must not leak sessions, and must leave the list stale for the next poll.
        if (outsStale)
        {
            outsStale = false;
            try { outs = Outputs.Match(Devices()); }
            catch { outsStale = true; throw; }
        }
        var outputs = outs.Select(o => new Output(o.Key, o.Name, o.Id == dev.ID)).ToList();
        var sessions = Sessions(dev);
        try
        {
            return new(master, AppGroups.From(sessions.Select(x =>
                new AppVolume(x.Key, x.Name, x.S.SimpleAudioVolume.Volume, x.S.SimpleAudioVolume.Mute))), Outputs: outputs);
        }
        finally { foreach (var x in sessions) x.S.Dispose(); }
    }

    /// Active render devices as (Id, FriendlyName). Disposes each device. Call under gate.
    List<(string Id, string Name)> Devices()
    {
        var list = new List<(string, string)>();
        foreach (var d in en.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
            using (d) list.Add((d.ID, d.FriendlyName));
        return list;
    }

    /// Sessions that are not expired and not System Sounds. The caller disposes them.
    List<(AudioSessionControl S, string Key, string Name)> Sessions(MMDevice dev)
    {
        var list = new List<(AudioSessionControl, string, string)>();
        var mgr = dev.AudioSessionManager;
        // The session list is a snapshot. RefreshSessions leaks about 6 KB per call, so refresh only on a new session.
        // A new session can be a new process on a reused PID, so drop the cached names too.
        if (newSession) { newSession = false; names.Clear(); mgr.RefreshSessions(); }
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
            // MainModule throws for elevated processes. The key is the fallback name, and the app gets no icon.
            try
            {
                if (p.MainModule is { } mod)
                {
                    exes[key] = mod.FileName;
                    if (mod.FileVersionInfo.FileDescription is { Length: > 0 } d) name = d;
                }
            }
            catch (Exception) { }
            return names[pid] = (key, name);
        }
        // InvalidOperationException: the process exited between GetProcessById and ProcessName.
        catch (Exception e) when (e is ArgumentException or InvalidOperationException) { return null; }
    }

    public bool Set(string target, double level) =>
        Apply(target, ep => ep.MasterVolumeLevelScalar = (float)level, v => v.Volume = (float)level);

    public bool Mute(string target, bool muted) =>
        Apply(target, ep => ep.Mute = muted, v => v.Mute = muted);

    public bool SetOutput(string key)
    {
        lock (gate)
        {
            if (outs.FirstOrDefault(o => o.Key == key) is not { Id: { } id }) return false;
            try { if (!PolicyConfig.SetDefault(id)) return false; }
            catch (Exception e) { Console.Error.WriteLine($"output: {e.Message}"); return false; }
            stale = true;
            return true;
        }
    }

    public byte[]? Icon(string key)
    {
        string? exe;
        lock (gate)
        {
            if (icons.TryGetValue(key, out var hit)) return hit;
            if (!exes.TryGetValue(key, out exe)) return null;
        }
        var png = AppIcons.Png(exe);
        lock (gate) icons[key] = png;
        return png;
    }

    bool Apply(string target, Action<AudioEndpointVolume> master, Action<SimpleAudioVolume> app)
    {
        lock (gate)
        {
            try
            {
                var dev = Device();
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
            catch (Exception e) { Console.Error.WriteLine($"volume: {e.Message}"); stale = true; return false; }
        }
    }

    public void OnDefaultDeviceChanged(DataFlow flow, Role role, string id) { if (flow == DataFlow.Render) stale = true; }
    public void OnDeviceStateChanged(string id, DeviceState state) => outsStale = true;
    public void OnDeviceAdded(string id) => outsStale = true;
    public void OnDeviceRemoved(string id) => outsStale = true;
    public void OnPropertyValueChanged(string id, PropertyKey key) { }

    public void Dispose()
    {
        timer.Dispose();
        en.UnregisterEndpointNotificationCallback(this);
        dev?.Dispose();
        en.Dispose();
    }
}
