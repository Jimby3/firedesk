using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.WebUtilities;

namespace FireDesk.Companion;

/// 6-digit pairing codes and device tokens. Only SHA-256 hashes of tokens are stored.
public class Pairing
{
    const int MaxMisses = 5;
    static readonly TimeSpan Life = TimeSpan.FromMinutes(10);
    readonly string path;
    readonly TimeProvider clock;
    readonly HashSet<string> hashes = [];
    readonly object gate = new();
    string code = "";
    DateTimeOffset issued;
    int misses;

    public Pairing(string configPath, TimeProvider clock)
    {
        path = configPath;
        this.clock = clock;
        if (Load()?["tokens"] is JsonArray tokens)
            foreach (var t in tokens) if (t?["hash"]?.GetValue<string>() is { } h) hashes.Add(h);
        Rotate();
    }

    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "FireDesk", "config.json");

    public string Code { get { lock (gate) { if (clock.GetUtcNow() - issued > Life) Rotate(); return code; } } }

    public string? TryPair(string? attempt)
    {
        lock (gate)
        {
            var current = Code;
            if (attempt is null || !CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(attempt), Encoding.UTF8.GetBytes(current)))
            {
                if (++misses >= MaxMisses) Rotate();
                return null;
            }
            var token = Base64UrlTextEncoder.Encode(RandomNumberGenerator.GetBytes(32));
            hashes.Add(Hash(token));
            Save();
            Rotate();
            return token;
        }
    }

    public bool IsValid(string? token)
    {
        if (token is null) return false;
        lock (gate) return hashes.Contains(Hash(token));
    }

    void Rotate()
    {
        code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        issued = clock.GetUtcNow();
        misses = 0;
        Console.WriteLine($"FireDesk pair code: {code}");
    }

    static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    JsonObject? Load() => File.Exists(path) ? JsonNode.Parse(File.ReadAllText(path)) as JsonObject : null;

    /// Keeps other config keys. Writes a temp file, then moves it, so a crash never leaves half a file.
    void Save()
    {
        var root = Load() ?? [];
        root["tokens"] = new JsonArray(hashes.Select(h => (JsonNode)new JsonObject { ["hash"] = h }).ToArray());
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, root.ToJsonString(new() { WriteIndented = true }));
        File.Move(tmp, path, overwrite: true);
    }
}
