using System.Text.Json;
using Echo.Core.Models;

namespace Echo.Core.Services;

/// <summary>Persisted queue snapshot (queue.json) — keep-queue parity (F06, Android ResumptionUtils).</summary>
public sealed record QueueState(
    IReadOnlyList<Track> Tracks,
    int Index,
    bool Shuffle,
    string Repeat);

/// <summary>
/// Saves/restores the playback queue across sessions. Serialization uses the
/// same System.Text.Json polymorphic settings as the Unified payloads, so a
/// stored <see cref="Track"/> round-trips through <see cref="QueueState"/>.
/// </summary>
public sealed class QueueStateStore
{
    private readonly string _filePath;

    public QueueStateStore(string? filePath = null)
    {
        _filePath = filePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Echo", "queue.json");
    }

    public string FilePath => _filePath;

    public void Save(PlaybackQueue queue)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
            var state = new QueueState(
                queue.Queue.ToList(), queue.CurrentIndex, queue.Shuffle, queue.Repeat.ToString());
            File.WriteAllText(_filePath, JsonSerializer.Serialize(state, JsonOpts));
        }
        catch { /* persistence is best-effort; playback must never crash on IO */ }
    }

    public QueueState? Load()
    {
        try
        {
            if (!File.Exists(_filePath)) return null;
            return JsonSerializer.Deserialize<QueueState>(File.ReadAllText(_filePath), JsonOpts);
        }
        catch { return null; }
    }

    public void Clear()
    {
        try { if (File.Exists(_filePath)) File.Delete(_filePath); } catch { }
    }

    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };
}
