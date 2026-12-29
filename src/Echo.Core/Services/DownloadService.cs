using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using Echo.Core.Clients;
using Echo.Core.Models;

namespace Echo.Core.Services;

public enum DownloadTaskType { Loading, Downloading, Merging, Tagging, SaveToUnified, Done, Error, Cancelled }

public partial class DownloadEntry : ObservableObject
{
    public required string Id { get; init; }
    public required Track Track { get; init; }
    public string? ContextId { get; init; }
    public string? ContextTitle { get; init; }
    [ObservableProperty] private DownloadTaskType _state = DownloadTaskType.Loading;
    [ObservableProperty] private double _progress;
    [ObservableProperty] private string? _error;
    [ObservableProperty] private string? _filePath;
}

/// <summary>
/// F13/F43 — mirror of download/Downloader.kt + tasks/*:
/// add/cancel/restart/cancelAll/delete + pipeline Loading→Downloading→
/// (Merging when multi-source)→Tagging→SaveToUnified. The actual Unified
/// registration is delegated to a callback (UnifiedExtension in the app).
/// </summary>
public sealed partial class DownloadService : ObservableObject
{
    private readonly HttpClient _http = new();
    private readonly Dictionary<string, CancellationTokenSource> _cts = new();
    private readonly string _downloadFolder;

    private readonly string _stateFile;

    public DownloadService(string? downloadFolder = null)
    {
        _downloadFolder = downloadFolder ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Echo", "Downloads");
        Directory.CreateDirectory(_downloadFolder);
        _stateFile = Path.Combine(
            Path.GetDirectoryName(Path.GetFullPath(_downloadFolder))!, "downloads-state.json");
        LoadPersisted();
    }

    // --- Persistence (Android download-db parity): entries survive restarts;
    // interrupted downloads come back as Error so the user can Restart them.
    private sealed class PersistedEntry
    {
        public required Track Track { get; set; }
        public string? ContextId { get; set; }
        public string? ContextTitle { get; set; }
        public string State { get; set; } = "Error";
        public double Progress { get; set; }
        public string? Error { get; set; }
        public string? FilePath { get; set; }
    }

    private void Persist()
    {
        try
        {
            var dto = Entries.Select(e => new PersistedEntry
            {
                Track = e.Track, ContextId = e.ContextId, ContextTitle = e.ContextTitle,
                State = e.State.ToString(), Progress = e.Progress, Error = e.Error, FilePath = e.FilePath,
            }).ToList();
            File.WriteAllText(_stateFile, JsonSerializer.Serialize(dto, JsonOpts));
        }
        catch { /* best-effort persistence */ }
    }

    private void LoadPersisted()
    {
        try
        {
            if (!File.Exists(_stateFile)) return;
            var dto = JsonSerializer.Deserialize<List<PersistedEntry>>(File.ReadAllText(_stateFile), JsonOpts);
            if (dto is null) return;
            foreach (var d in dto)
            {
                var entry = new DownloadEntry
                {
                    Id = d.Track.Id, Track = d.Track, ContextId = d.ContextId,
                    ContextTitle = d.ContextTitle, Progress = d.Progress,
                    Error = d.Error, FilePath = d.FilePath,
                };
                entry.State = Enum.TryParse<DownloadTaskType>(d.State, out var s) ? s : DownloadTaskType.Error;
                if (entry.State is DownloadTaskType.Downloading or DownloadTaskType.Loading
                    or DownloadTaskType.Merging or DownloadTaskType.Tagging or DownloadTaskType.SaveToUnified)
                {
                    entry.State = DownloadTaskType.Error;
                    entry.Error = "Interrupted — press Restart to download again";
                    entry.Progress = 0;
                }
                Entries.Add(entry);
            }
        }
        catch { /* corrupt state file: start empty */ }
    }

    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };

    [ObservableProperty] private DownloadEntry? _selected;

    public System.Collections.ObjectModel.ObservableCollection<DownloadEntry> Entries { get; } = new();

    /// <summary>Hook: UnifiedExtension registers downloaded tracks here (SaveToUnifiedTask).</summary>
    public Func<Track, string, Task>? OnSavedToUnified { get; set; }

    /// <summary>Resolves the media URL for a track (extension DownloadClient / streamable).</summary>
    public Func<Track, Task<LoadedStreamable>>? MediaResolver { get; set; }

    public async Task DownloadAsync(Track track, string? contextId = null, string? contextTitle = null)
    {
        var entry = new DownloadEntry
        {
            Id = track.Id, Track = track, ContextId = contextId, ContextTitle = contextTitle,
        };
        Entries.Add(entry);
        var cts = new CancellationTokenSource();
        _cts[entry.Id] = cts;
        try
        {
            entry.State = DownloadTaskType.Loading;
            if (MediaResolver is null) throw ClientException.NotSupported("Download (no media resolver)");
            var media = await MediaResolver(track);
            var source = media.Sources.FirstOrDefault()
                ?? throw new EchoException("Extension returned no downloadable source");

            entry.State = DownloadTaskType.Downloading;
            var ext = Path.GetExtension(new Uri(source.Url).AbsolutePath);
            if (string.IsNullOrWhiteSpace(ext) || ext.Length > 5) ext = ".mp3";
            var safe = string.Concat(track.Title.Split(Path.GetInvalidFileNameChars(), StringSplitOptions.RemoveEmptyEntries));
            var path = Path.Combine(_downloadFolder, $"{safe}{ext}");
            await DownloadFileAsync(source, path, entry, cts.Token);

            if (media.Sources.Count > 1) entry.State = DownloadTaskType.Merging; // multi-source: first source wins on Windows (documented)
            entry.State = DownloadTaskType.Tagging;
            TryTag(path, track);

            entry.State = DownloadTaskType.SaveToUnified;
            entry.FilePath = path;
            if (OnSavedToUnified is not null) await OnSavedToUnified(track, path);
            entry.State = DownloadTaskType.Done;
            entry.Progress = 1;
        }
        catch (OperationCanceledException)
        {
            entry.State = DownloadTaskType.Cancelled;
            if (entry.FilePath is not null && File.Exists(entry.FilePath)) File.Delete(entry.FilePath);
        }
        catch (Exception ex)
        {
            entry.State = DownloadTaskType.Error;
            entry.Error = ex.Message;
        }
        finally { _cts.Remove(entry.Id); Persist(); }
    }

    private async Task DownloadFileAsync(StreamableSource source, string path, DownloadEntry entry, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, source.Url);
        if (source.Headers is not null)
            foreach (var (k, v) in source.Headers) req.Headers.TryAddWithoutValidation(k, v);
        using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
        resp.EnsureSuccessStatusCode();
        var total = resp.Content.Headers.ContentLength ?? -1;
        await using var srcStream = await resp.Content.ReadAsStreamAsync(ct);
        await using var dst = File.Create(path);
        var buf = new byte[81920];
        long done = 0; int read;
        while ((read = await srcStream.ReadAsync(buf, ct)) > 0)
        {
            await dst.WriteAsync(buf.AsMemory(0, read), ct);
            done += read;
            if (total > 0) entry.Progress = (double)done / total;
        }
        entry.FilePath = path;
    }

    private static void TryTag(string path, Track track)
    {
        try
        {
            var file = TagLib.File.Create(path);
            if (!string.IsNullOrWhiteSpace(track.Title)) file.Tag.Title = track.Title;
            if (track.Artists.Count > 0) file.Tag.Performers = track.Artists.Select(a => a.Title).ToArray();
            if (track.Album is not null) file.Tag.Album = track.Album.Title;
            file.Save();
        }
        catch { /* tagging is best-effort, as in TaggingTask */ }
    }

    public void Cancel(string trackId)
    {
        if (_cts.TryGetValue(trackId, out var cts)) cts.Cancel();
    }

    public void CancelAll()
    {
        foreach (var cts in _cts.Values) cts.Cancel();
    }

    public Task RestartAsync(DownloadEntry entry)
    {
        Entries.Remove(entry);
        return DownloadAsync(entry.Track, entry.ContextId, entry.ContextTitle);
    }

    public void DeleteDownload(string trackId)
    {
        Cancel(trackId);
        var entry = Entries.FirstOrDefault(e => e.Id == trackId);
        if (entry is null) return;
        if (entry.FilePath is not null && File.Exists(entry.FilePath)) File.Delete(entry.FilePath);
        Entries.Remove(entry);
        Persist();
    }

    public void DeleteContext(string contextId)
    {
        foreach (var entry in Entries.Where(e => e.ContextId == contextId).ToList())
            DeleteDownload(entry.Id);
    }
}
