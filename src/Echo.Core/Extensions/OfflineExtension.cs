using Echo.Core.Clients;
using Echo.Core.Helpers;
using Echo.Core.Models;
using Echo.Core.Services;

namespace Echo.Core.Extensions;

/// <summary>
/// F17/F39 — Windows rewrite of builtin/offline/OfflineExtension.kt:
/// MediaStore scan becomes a recursive folder scan (TagLibSharp metadata),
/// settings mirror the Android ones (blacklist folders/keywords, artist
/// exclusions, duration filter, refresh on reload, tabs).
/// Ids: track = file path, album = folder+album tag, artist = performer,
/// playlist = .m3u/.m3u8 files (read + write on edit).
/// </summary>
public sealed class OfflineExtensionClient : IMusicExtensionClient
{
    private readonly SettingsService _settings;
    private readonly object _lock = new();
    private List<Track> _tracks = new();
    private bool _loaded;

    public OfflineExtensionClient(SettingsService settings)
    {
        _settings = settings;
        Metadata = new ExtensionMetadata
        {
            ClassName = "Echo.Core.Extensions.OfflineExtensionClient",
            Path = "builtin://offline",
            Type = ExtensionType.Music,
            Id = "offline",
            Name = "Offline",
            Version = "windows-1.0",
            Description = "Plays audio files from your Windows folders.",
            Author = "Echo for Windows (builtin)",
            IsEnabled = true,
        };
    }

    public ExtensionMetadata Metadata { get; }
    public bool SupportsHomeFeed => true;
    public bool SupportsLibraryFeed => true;
    public bool SupportsSearchFeed => true;
    public bool SupportsQuickSearch => true;
    public bool SupportsRadio => true;
    public bool SupportsDownload => false;
    public bool SupportsPlaylistEdit => true;

    public IReadOnlyList<string> AudioFolders { get; set; } = Array.Empty<string>();
    public IReadOnlyList<Track> Tracks { get { EnsureLoaded(); return _tracks; } }

    public void Reload() { lock (_lock) { _loaded = false; } }

    private void EnsureLoaded()
    {
        lock (_lock)
        {
            if (_loaded && !_settings.RefreshLibraryOnReload) return;
            _tracks = Scan();
            _loaded = true;
        }
    }

    public IReadOnlyList<Track> Scan()
    {
        var results = new List<Track>();
        var blackFolders = Split(_settings.BlacklistFolders);
        var blackKeywords = Split(_settings.BlacklistFolderKeywords);
        var artistExclusions = Split(_settings.ArtistExclusions);
        foreach (var folder in AudioFolders)
        {
            if (!Directory.Exists(folder)) continue;
            foreach (var file in Directory.EnumerateFiles(folder, "*.*", SearchOption.AllDirectories))
            {
                var ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext is not (".mp3" or ".flac" or ".ogg" or ".oga" or ".m4a" or ".wav" or ".opus" or ".aac" or ".wma"))
                    continue;
                var dir = Path.GetDirectoryName(file) ?? "";
                if (blackFolders.Any(f => string.Equals(f.TrimEnd('\\', '/'), dir.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase)))
                    continue;
                if (blackKeywords.Any(k => dir.Contains(k, StringComparison.OrdinalIgnoreCase)))
                    continue;
                var track = ReadTrack(file);
                if (artistExclusions.Any(a => track.Artists.Any(x => string.Equals(x.Title, a, StringComparison.OrdinalIgnoreCase))))
                    continue;
                if (_settings.DurationFilter > 0 && track.DurationMs is { } d && d < _settings.DurationFilter * 1000L)
                    continue;
                results.Add(track);
            }
        }
        return results.OrderBy(t => t.Title, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static string[] Split(string s) =>
        s.Split(new[] { ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private Track ReadTrack(string path)
    {
        string title = Path.GetFileNameWithoutExtension(path);
        string[] performers = Array.Empty<string>();
        string? album = null;
        long? durationMs = null;
        try
        {
            var f = TagLib.File.Create(path);
            if (!string.IsNullOrWhiteSpace(f.Tag.Title)) title = f.Tag.Title!;
            performers = f.Tag.Performers ?? Array.Empty<string>();
            album = f.Tag.Album;
            durationMs = (long)f.Properties.Duration.TotalMilliseconds;
        }
        catch { /* untagged file: filename fallback (ParseFileName) */ }

        if (performers.Length == 0)
        {
            var (artist, song) = ParseFileName(title);
            if (artist is not null) performers = new[] { artist };
            if (song is not null) title = song;
        }

        var folder = Path.GetDirectoryName(path) ?? "";
        return new Track
        {
            Id = path,
            Title = title,
            Artists = performers.Select(p => new Artist { Id = "artist:" + p, Title = p }).ToList(),
            Album = album is null ? null : new Album { Id = "album:" + folder + "|" + album, Title = album },
            DurationMs = durationMs,
            Cover = null,
            Streamables = new List<Streamable>
            {
                new(path, 0, StreamableMediaType.Server, "Original"),
            },
            Extras = new Dictionary<string, string> { ["extension_id"] = "offline", ["folder"] = folder },
        };
    }

    /// <summary>"Artist - Title" filename convention (used when tags are absent). Pure + unit-tested.</summary>
    public static (string? Artist, string? Title) ParseFileName(string fileNameWithoutExt)
    {
        var idx = fileNameWithoutExt.IndexOf(" - ", StringComparison.Ordinal);
        if (idx <= 0) return (null, null);
        var artist = fileNameWithoutExt[..idx].Trim();
        var title = fileNameWithoutExt[(idx + 3)..].Trim();
        return (artist.Length > 0 ? artist : null, title.Length > 0 ? title : null);
    }

    // --- Feeds ---
    public Task<Feed<Shelf>> LoadHomeFeed() => Task.FromResult(HomeFeed());
    public Task<Feed<Shelf>> LoadLibraryFeed() => Task.FromResult(new Feed<Shelf>(
        new[] { new Tab("songs", "Songs"), new Tab("albums", "Albums"), new Tab("artists", "Artists"),
                new Tab("recently_added", "Recently added"), new Tab("playlists", "Playlists") },
        tab => Task.FromResult(new FeedData<Shelf>(new PagedData<Shelf>.Single(() => Task.FromResult<IReadOnlyList<Shelf>>(TabShelves(tab?.Id ?? "songs")))))));
    public Task<Feed<Shelf>> LoadSearchFeed(string query) => Task.FromResult(new Feed<Shelf>(
        new[] { new Tab("all", query) },
        _ => Task.FromResult(new FeedData<Shelf>(new PagedData<Shelf>.Single(
            () => Task.FromResult<IReadOnlyList<Shelf>>(new[] { Shelf.ListsOfTracks("Songs", SearchTracks(query)) }))))));
    public Task<IReadOnlyList<QuickSearchItem>> LoadQuickSearch(string query) =>
        Task.FromResult<IReadOnlyList<QuickSearchItem>>(
            SearchTracks(query).Take(10).Select(t => new QuickSearchItem(t.Id, t.Title, t.Cover, t.Subtitle)).ToList());

    private Feed<Shelf> HomeFeed() => new(
        new[] { new Tab("home", "Home") },
        _ => Task.FromResult(new FeedData<Shelf>(new PagedData<Shelf>.Single(() => Task.FromResult<IReadOnlyList<Shelf>>(new[]
        {
            Shelf.ListsOfTracks("Songs", Tracks.Take(50)),
            Shelf.Media("Albums", Albums().Cast<EchoMediaItem>()),
            Shelf.Media("Artists", Artists().Cast<EchoMediaItem>()),
        })))));

    private IReadOnlyList<Shelf> TabShelves(string tab) => tab switch
    {
        "albums" => new[] { Shelf.Media("Albums", Albums().Cast<EchoMediaItem>()) },
        "artists" => new[] { Shelf.Media("Artists", Artists().Cast<EchoMediaItem>()) },
        "recently_added" => new[]
        {
            Shelf.ListsOfTracks("Recently added",
                Tracks.Where(t => File.Exists(t.Id)).OrderByDescending(t => File.GetLastWriteTime(t.Id)).Take(50)),
        },
        "playlists" => new[] { Shelf.Media("Playlists", PlaylistFiles().Cast<EchoMediaItem>()) },
        _ => new[] { Shelf.ListsOfTracks("Songs", Tracks) },
    };

    public IReadOnlyList<Track> SearchTracks(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return Tracks;
        return Tracks.Where(t =>
            t.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
            t.Artists.Any(a => a.Title.Contains(query, StringComparison.OrdinalIgnoreCase)) ||
            (t.Album?.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
    }

    public IReadOnlyList<Album> Albums() => Tracks
        .Where(t => t.Album is not null)
        .GroupBy(t => t.Album!.Id)
        .Select(g => g.First().Album!)
        .OrderBy(a => a.Title, StringComparer.OrdinalIgnoreCase).ToList();

    public IReadOnlyList<Artist> Artists() => Tracks
        .SelectMany(t => t.Artists)
        .GroupBy(a => a.Id)
        .Select(g => g.First())
        .OrderBy(a => a.Title, StringComparer.OrdinalIgnoreCase).ToList();

    public IReadOnlyList<Playlist> PlaylistFiles()
    {
        var list = new List<Playlist>();
        foreach (var folder in AudioFolders)
        {
            if (!Directory.Exists(folder)) continue;
            foreach (var file in Directory.EnumerateFiles(folder, "*.m3u*", SearchOption.AllDirectories))
            {
                list.Add(new Playlist
                {
                    Id = file, Title = Path.GetFileNameWithoutExtension(file),
                    IsEditable = true, Extras = new() { ["extension_id"] = "offline" },
                });
            }
        }
        return list;
    }

    // --- Item loading ---
    public Task<Track> LoadTrack(string id) =>
        Tracks.FirstOrDefault(t => t.Id == id) is { } t
            ? Task.FromResult(t) : throw new EchoException($"Track not found: {id}");

    public Task<LoadedStreamable> LoadStreamableMedia(Streamable streamable)
    {
        var uri = streamable.Id.Contains("://")
            ? streamable.Id
            : new Uri(streamable.Id).AbsoluteUri;
        return Task.FromResult(new LoadedStreamable(StreamableMediaType.Server,
            new[] { new StreamableSource(uri) }));
    }

    public Task<Album> LoadAlbum(string id) =>
        Albums().FirstOrDefault(a => a.Id == id) is { } a
            ? Task.FromResult(a) : throw new EchoException($"Album not found: {id}");
    public Task<Feed<Track>> LoadAlbumTracks(string id) => Task.FromResult(new Feed<Track>(
        new[] { new Tab("tracks", "Tracks") },
        _ => Task.FromResult(new FeedData<Track>(new PagedData<Track>.Single(
            () => Task.FromResult<IReadOnlyList<Track>>(Tracks.Where(t => t.Album?.Id == id).ToList()))))));

    public Task<Artist> LoadArtist(string id) =>
        Artists().FirstOrDefault(a => a.Id == id) is { } a
            ? Task.FromResult(a) : throw new EchoException($"Artist not found: {id}");
    public Task<Feed<Shelf>> LoadArtistFeed(string id) => Task.FromResult(new Feed<Shelf>(
        new[] { new Tab("tracks", "Tracks"), new Tab("albums", "Albums") },
        tab => Task.FromResult(new FeedData<Shelf>(new PagedData<Shelf>.Single(() => Task.FromResult<IReadOnlyList<Shelf>>(
            tab?.Id == "albums"
                ? new[] { Shelf.Media("Albums", Albums().Where(a => Tracks.Any(t => t.Album?.Id == a.Id && t.Artists.Any(x => x.Id == id))).Cast<EchoMediaItem>()) }
                : new[] { Shelf.ListsOfTracks("Tracks", Tracks.Where(t => t.Artists.Any(x => x.Id == id))) }))))));

    public Task<Playlist> LoadPlaylist(string id) =>
        PlaylistFiles().FirstOrDefault(p => p.Id == id) is { } p
            ? Task.FromResult(p) : throw new EchoException($"Playlist not found: {id}");
    public Task<Feed<Track>> LoadPlaylistTracks(string id) => Task.FromResult(new Feed<Track>(
        new[] { new Tab("tracks", "Tracks") },
        _ => Task.FromResult(new FeedData<Track>(new PagedData<Track>.Single(
            () => Task.FromResult<IReadOnlyList<Track>>(ReadM3u(id)))))));

    public IReadOnlyList<Track> ReadM3u(string path)
    {
        if (!File.Exists(path)) return Array.Empty<Track>();
        var byPath = Tracks.ToDictionary(t => t.Id, StringComparer.OrdinalIgnoreCase);
        var result = new List<Track>();
        foreach (var line in File.ReadLines(path))
        {
            var l = line.Trim();
            if (l.Length == 0 || l.StartsWith('#')) continue;
            if (byPath.TryGetValue(l, out var t)) result.Add(t);
            else if (File.Exists(l)) result.Add(ReadTrack(l));
        }
        return result;
    }

    public Task LaunchRadio(EchoMediaItem item) => Task.CompletedTask;
    public Task<IReadOnlyList<Track>> LoadRadioTracks(Radio radio) =>
        Task.FromResult<IReadOnlyList<Track>>(Tracks.ToList());

    // --- Local playlist editing over .m3u files ---
    public Task<IReadOnlyList<Playlist>> ListEditablePlaylists() => Task.FromResult(PlaylistFiles());
    public async Task<string> CreatePlaylist(string title, string? description = null)
    {
        var folder = AudioFolders.FirstOrDefault() ?? Directory.GetCurrentDirectory();
        var path = Path.Combine(folder, title + ".m3u");
        await File.WriteAllTextAsync(path, "#EXTM3U\n");
        Reload();
        return path;
    }
    public Task DeletePlaylist(string id) { if (File.Exists(id)) File.Delete(id); Reload(); return Task.CompletedTask; }
    public Task EditPlaylistMetadata(string id, string title, string? description)
    {
        if (File.Exists(id))
        {
            var dir = Path.GetDirectoryName(id)!;
            File.Move(id, Path.Combine(dir, title + Path.GetExtension(id)), overwrite: true);
        }
        Reload(); return Task.CompletedTask;
    }
    public Task AddTracksToPlaylist(string id, IReadOnlyList<Track> tracks)
    {
        var lines = ReadM3u(id).Select(t => t.Id).Concat(tracks.Select(t => t.Id));
        File.WriteAllText(id, "#EXTM3U\n" + string.Join("\n", lines) + "\n");
        Reload(); return Task.CompletedTask;
    }
    public Task RemoveTracksFromPlaylist(string id, IReadOnlyList<Track> tracks)
    {
        var remove = tracks.Select(t => t.Id).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var keep = ReadM3u(id).Where(t => !remove.Contains(t.Id)).Select(t => t.Id);
        File.WriteAllText(id, "#EXTM3U\n" + string.Join("\n", keep) + "\n");
        Reload(); return Task.CompletedTask;
    }
    public Task MoveTrackInPlaylist(string id, int from, int to)
    {
        var list = ReadM3u(id).ToList();
        if (from < 0 || to < 0 || from >= list.Count || to >= list.Count) return Task.CompletedTask;
        (list[from], list[to]) = (list[to], list[from]);
        File.WriteAllText(id, "#EXTM3U\n" + string.Join("\n", list.Select(t => t.Id)) + "\n");
        Reload(); return Task.CompletedTask;
    }
}
