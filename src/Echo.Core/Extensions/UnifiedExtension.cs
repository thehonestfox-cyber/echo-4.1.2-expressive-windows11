using System.Text.Json;
using Echo.Core.Clients;
using Echo.Core.Helpers;
using Echo.Core.Models;
using Microsoft.Data.Sqlite;

namespace Echo.Core.Extensions;

/// <summary>
/// F18/F38/F44 — Windows rewrite of builtin/unified/UnifiedExtension.kt +
/// UnifiedDatabase.kt (Room → SQLite library.db). Aggregates the active music
/// extensions and persists: liked, saved, following, hidden, editable
/// playlists (with tracks/order), play history, downloaded tracks.
/// Track ids are stored as JSON blobs keyed by (extension_id, item_id) plus
/// a denormalized title for offline/library display.
/// </summary>
public sealed class UnifiedExtensionClient : IMusicExtensionClient, IDisposable
{
    private readonly SqliteConnection _db;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IReadOnlyList<IMusicExtensionClient> _musicExtensions = Array.Empty<IMusicExtensionClient>();

    public const string UnifiedId = "unified";

    public UnifiedExtensionClient(string? dbPath = null)
    {
        var path = dbPath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Echo", "library.db");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        _db = new SqliteConnection($"Data Source={path}");
        _db.Open();
        InitSchema();
        Metadata = new ExtensionMetadata
        {
            ClassName = "Echo.Core.Extensions.UnifiedExtensionClient",
            Path = "builtin://unified",
            Type = ExtensionType.Music,
            Id = UnifiedId,
            Name = "Unified",
            Version = "windows-1.0",
            Description = "Your library across all extensions: liked, saved, playlists, history and downloads.",
            Author = "Echo for Windows (builtin)",
            IsEnabled = true,
        };
    }

    public ExtensionMetadata Metadata { get; }
    public bool SupportsHomeFeed => true;
    public bool SupportsLibraryFeed => true;
    public bool SupportsSearchFeed => true;
    public bool SupportsRadio => true;
    public bool SupportsLike => true;
    public bool SupportsSave => true;
    public bool SupportsFollow => true;
    public bool SupportsHide => true;
    public bool SupportsShare => true;
    public bool SupportsPlaylistEdit => true;

    /// <summary>UnifiedExtension.setMusicExtensions (Android).</summary>
    public void SetMusicExtensions(IReadOnlyList<IMusicExtensionClient> extensions) =>
        _musicExtensions = extensions;

    private void InitSchema()
    {
        using var cmd = _db.CreateCommand();
        cmd.CommandText = """
        CREATE TABLE IF NOT EXISTS flags(
          extension_id TEXT NOT NULL, item_id TEXT NOT NULL, kind TEXT NOT NULL, value INTEGER NOT NULL,
          payload TEXT, PRIMARY KEY(extension_id,item_id,kind));
        CREATE TABLE IF NOT EXISTS playlists(
          id TEXT PRIMARY KEY, title TEXT NOT NULL, description TEXT, cover TEXT, privacy TEXT);
        CREATE TABLE IF NOT EXISTS playlist_tracks(
          playlist_id TEXT NOT NULL, position INTEGER NOT NULL, track_json TEXT NOT NULL,
          PRIMARY KEY(playlist_id,position));
        CREATE TABLE IF NOT EXISTS history(
          extension_id TEXT NOT NULL, item_id TEXT NOT NULL, title TEXT NOT NULL,
          played_at INTEGER NOT NULL, payload TEXT);
        CREATE TABLE IF NOT EXISTS downloads(
          extension_id TEXT NOT NULL, item_id TEXT NOT NULL, file_path TEXT NOT NULL, payload TEXT,
          PRIMARY KEY(extension_id,item_id));
        """;
        cmd.ExecuteNonQuery();
    }

    private static (string Ext, string Id) Split(EchoMediaItem item) =>
        (string.IsNullOrEmpty(item.ExtensionId) ? "unified" : item.ExtensionId, item.Id);

    private async Task SetFlag(EchoMediaItem item, string kind, bool value)
    {
        await _gate.WaitAsync();
        try
        {
            var (ext, id) = Split(item);
            using var cmd = _db.CreateCommand();
            cmd.CommandText = """
            INSERT INTO flags(extension_id,item_id,kind,value,payload) VALUES($e,$i,$k,$v,$p)
            ON CONFLICT(extension_id,item_id,kind) DO UPDATE SET value=$v,payload=$p;
            """;
            cmd.Parameters.AddWithValue("$e", ext);
            cmd.Parameters.AddWithValue("$i", id);
            cmd.Parameters.AddWithValue("$k", kind);
            cmd.Parameters.AddWithValue("$v", value ? 1 : 0);
            cmd.Parameters.AddWithValue("$p", JsonSerializer.Serialize(item));
            cmd.ExecuteNonQuery();
        }
        finally { _gate.Release(); }
    }

    private async Task<bool> GetFlag(EchoMediaItem item, string kind)
    {
        await _gate.WaitAsync();
        try
        {
            var (ext, id) = Split(item);
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT value FROM flags WHERE extension_id=$e AND item_id=$i AND kind=$k";
            cmd.Parameters.AddWithValue("$e", ext);
            cmd.Parameters.AddWithValue("$i", id);
            cmd.Parameters.AddWithValue("$k", kind);
            var v = cmd.ExecuteScalar();
            return v is not null && Convert.ToInt64(v) == 1;
        }
        finally { _gate.Release(); }
    }

    private async Task<IReadOnlyList<Track>> GetFlaggedTracks(string kind)
    {
        await _gate.WaitAsync();
        try
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT payload FROM flags WHERE kind=$k AND value=1 ORDER BY rowid";
            cmd.Parameters.AddWithValue("$k", kind);
            var list = new List<Track>();
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var track = JsonSerializer.Deserialize<Track>(r.GetString(0), JsonOpts);
                if (track is not null) list.Add(track);
            }
            return list;
        }
        finally { _gate.Release(); }
    }

    public Task LikeItem(EchoMediaItem item, bool like) => SetFlag(item, "liked", like);
    public Task<bool> IsItemLiked(EchoMediaItem item) => GetFlag(item, "liked");
    public Task SaveToLibrary(EchoMediaItem item, bool save) => SetFlag(item, "saved", save);
    public Task<bool> IsItemSaved(EchoMediaItem item) => GetFlag(item, "saved");
    public Task FollowItem(EchoMediaItem item, bool follow) => SetFlag(item, "following", follow);
    public Task<bool> IsFollowing(EchoMediaItem item) => GetFlag(item, "following");
    public Task HideItem(EchoMediaItem item, bool hide) => SetFlag(item, "hidden", hide);
    public Task<bool> IsItemHidden(EchoMediaItem item) => GetFlag(item, "hidden");
    public Task ShareItem(EchoMediaItem item) =>
        Task.FromResult(item); // caller puts text/uri on clipboard; Unified just records nothing (Android onShare)

    // --- Playback tracking (UnifiedExtension.onTrackChanged etc.) ---
    public async Task OnTrackChanged(Track track)
    {
        await _gate.WaitAsync();
        try
        {
            var (ext, id) = Split(track);
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "INSERT INTO history(extension_id,item_id,title,played_at,payload) VALUES($e,$i,$t,$w,$p)";
            cmd.Parameters.AddWithValue("$e", ext);
            cmd.Parameters.AddWithValue("$i", id);
            cmd.Parameters.AddWithValue("$t", track.Title);
            cmd.Parameters.AddWithValue("$w", DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            cmd.Parameters.AddWithValue("$p", JsonSerializer.Serialize(track, JsonOpts));
            cmd.ExecuteNonQuery();
        }
        finally { _gate.Release(); }
    }

    /// <summary>SaveToUnifiedTask target: registers a downloaded file (F44 cached songs).</summary>
    public async Task RegisterDownload(Track track, string filePath)
    {
        await _gate.WaitAsync();
        try
        {
            var (ext, id) = Split(track);
            using var cmd = _db.CreateCommand();
            cmd.CommandText = """
            INSERT INTO downloads(extension_id,item_id,file_path,payload) VALUES($e,$i,$f,$p)
            ON CONFLICT(extension_id,item_id) DO UPDATE SET file_path=$f,payload=$p;
            """;
            cmd.Parameters.AddWithValue("$e", ext);
            cmd.Parameters.AddWithValue("$i", id);
            cmd.Parameters.AddWithValue("$f", filePath);
            cmd.Parameters.AddWithValue("$p", JsonSerializer.Serialize(track, JsonOpts));
            cmd.ExecuteNonQuery();
        }
        finally { _gate.Release(); }
    }

    // --- Feeds: delegate to first supporting extension, else local shelves ---
    private IMusicExtensionClient? Delegate(string feature) => _musicExtensions.FirstOrDefault(e =>
        feature switch
        {
            "home" => e.SupportsHomeFeed, "library" => e.SupportsLibraryFeed,
            "search" => e.SupportsSearchFeed, _ => false,
        });

    public Task<Feed<Shelf>> LoadHomeFeed()
    {
        var exts = _musicExtensions
            .Where(e => e.SupportsHomeFeed && e.Metadata.Id != UnifiedId).ToList();
        if (exts.Count == 0) return Task.FromResult(LocalHomeFeed());
        // Merge every provider's home shelves into one feed (per-provider
        // failures degrade to an error shelf, never a blank home).
        return Task.FromResult(new Feed<Shelf>(
            new[] { new Tab("home", "Home") },
            async _ => new FeedData<Shelf>(new PagedData<Shelf>.Single(async () =>
            {
                var shelves = new List<Shelf>();
                var seen = new HashSet<string>();
                foreach (var ext in exts)
                {
                    try
                    {
                        var feed = await ext.LoadHomeFeed();
                        var data = await feed.GetPagedData(feed.Tabs.FirstOrDefault());
                        foreach (var shelf in await data.PagedData.LoadAll())
                        {
                            bool empty = shelf.Kind != ShelfKind.Error
                                && (shelf.Tracks is null || shelf.Tracks.Count == 0)
                                && (shelf.Items is null || shelf.Items.Count == 0);
                            if (empty) continue;
                            var key = shelf.Title + "|" + (shelf.Tracks?.FirstOrDefault()?.Id
                                ?? shelf.Items?.FirstOrDefault()?.Id ?? "");
                            if (seen.Add(key)) shelves.Add(shelf);
                        }
                    }
                    catch (Exception ex)
                    {
                        // Providers may fail with non-Echo errors too (e.g.
                        // JsonException on an HTML block page): degrade to
                        // an error shelf instead of blanking the whole home.
                        shelves.Add(Shelf.Error($"{ext.Metadata.Name}: {ex.Message}"));
                    }
                }
                if (shelves.Count == 0)
                    shelves.Add(Shelf.Error("No home content from any provider (check the internet connection)"));
                return (IReadOnlyList<Shelf>)shelves;
            }))));
    }

    /// <summary>Aggregates quick search across every supporting extension.</summary>
    public async Task<IReadOnlyList<QuickSearchItem>> LoadQuickSearch(string query)
    {
        var results = new List<QuickSearchItem>();
        var seen = new HashSet<string>();
        foreach (var ext in _musicExtensions.Where(e => e.SupportsQuickSearch && e.Metadata.Id != UnifiedId))
        {
            try
            {
                foreach (var item in await ext.LoadQuickSearch(query))
                    if (seen.Add(item.Id + "|" + item.Title)) results.Add(item);
            }
            catch (Exception) { /* per-provider failures are non-fatal */ }
        }
        return results;
    }

    public async Task<Feed<Shelf>> LoadLibraryFeed()
    {
        var tabs = new List<Tab>
        {
            new("liked", "Liked songs"), new("saved", "Saved"), new("playlists", "Playlists"),
            new("history", "History"), new("downloads", "Downloads"),
        };
        // Provider library tabs (e.g. Spotify "Your playlists"/"Liked songs"):
        // prefixed "<extId>:<tabId>" so the local Unified tabs keep working.
        foreach (var ext in _musicExtensions.Where(e => e.Metadata.Id != UnifiedId && e.SupportsLibraryFeed))
        {
            try
            {
                var providerFeed = await ext.LoadLibraryFeed();
                foreach (var t in providerFeed.Tabs)
                    tabs.Add(new Tab($"{ext.Metadata.Id}:{t.Id}", $"{ext.Metadata.Name}: {t.Title}"));
            }
            catch (Exception) { /* provider library unavailable: local tabs still work */ }
        }
        return new Feed<Shelf>(tabs, async tab => new FeedData<Shelf>(new PagedData<Shelf>.Single(async () =>
        {
            var tabId = tab?.Id ?? "liked";
            var colon = tabId.IndexOf(':');
            if (colon > 0)
            {
                var extId = tabId[..colon];
                var innerId = tabId[(colon + 1)..];
                var ext = _musicExtensions.FirstOrDefault(e => e.Metadata.Id == extId);
                if (ext is not null)
                {
                    try
                    {
                        var providerFeed = await ext.LoadLibraryFeed();
                        var innerTab = providerFeed.Tabs.FirstOrDefault(t => t.Id == innerId)
                            ?? providerFeed.Tabs.FirstOrDefault();
                        var data = await providerFeed.GetPagedData(innerTab);
                        return await data.PagedData.LoadAll();
                    }
                    catch (Exception ex)
                    {
                        return (IReadOnlyList<Shelf>)new[] { Shelf.Error($"{ext.Metadata.Name}: {ex.Message}") };
                    }
                }
            }
            var tracks = tabId switch
            {
                "liked" => await GetFlaggedTracks("liked"),
                "saved" => await GetFlaggedTracks("saved"),
                "history" => await GetHistory(),
                "downloads" => await GetDownloads(),
                _ => Array.Empty<Track>(),
            };
            if (tabId == "playlists")
                return (IReadOnlyList<Shelf>)new[] { Shelf.Media("Playlists", (await ListEditablePlaylists()).Cast<EchoMediaItem>()) };
            return new[] { Shelf.ListsOfTracks(tab?.Title ?? "Songs", tracks) };
        })));
    }

    private Feed<Shelf> LocalHomeFeed() => new(
        new[] { new Tab("home", "Home") },
        _ => Task.FromResult(new FeedData<Shelf>(new PagedData<Shelf>.Single(async () => new[]
        {
            Shelf.ListsOfTracks("Liked songs", await GetFlaggedTracks("liked")),
            Shelf.ListsOfTracks("Recently played", await GetHistory()),
            Shelf.ListsOfTracks("Downloads", await GetDownloads()),
        }))));

    private async Task<IReadOnlyList<Track>> GetHistory()
    {
        await _gate.WaitAsync();
        try
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT payload FROM history ORDER BY played_at DESC LIMIT 100";
            var list = new List<Track>();
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var t = JsonSerializer.Deserialize<Track>(r.GetString(0), JsonOpts);
                if (t is not null) list.Add(t);
            }
            return list;
        }
        finally { _gate.Release(); }
    }

    private async Task<IReadOnlyList<Track>> GetDownloads()
    {
        await _gate.WaitAsync();
        try
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT payload FROM downloads ORDER BY rowid DESC";
            var list = new List<Track>();
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var t = JsonSerializer.Deserialize<Track>(r.GetString(0), JsonOpts);
                if (t is not null) list.Add(t);
            }
            return list;
        }
        finally { _gate.Release(); }
    }

    public async Task<Feed<Shelf>> LoadSearchFeed(string query)
    {
        var exts = _musicExtensions
            .Where(e => e.SupportsSearchFeed && e.Metadata.Id != UnifiedId).ToList();
        if (exts.Count == 0)
        {
            var liked = await GetFlaggedTracks("liked");
            var hits = liked.Where(t => t.Title.Contains(query, StringComparison.OrdinalIgnoreCase)).ToList();
            return new Feed<Shelf>(new[] { new Tab("all", query) },
                _ => Task.FromResult(new FeedData<Shelf>(new PagedData<Shelf>.Single(
                    () => Task.FromResult<IReadOnlyList<Shelf>>(new[] { Shelf.ListsOfTracks("Songs", hits) })))));
        }
        // One tab per extension (mirrors Android Unified aggregating every music extension).
        var tabs = exts.Select(e => new Tab(e.Metadata.Id, e.Metadata.Name)).ToList();
        return new Feed<Shelf>(tabs, async tab =>
        {
            var ext = exts.FirstOrDefault(e => tab is null || e.Metadata.Id == tab.Id) ?? exts[0];
            try
            {
                var feed = await ext.LoadSearchFeed(query);
                return await feed.GetPagedData(feed.Tabs.FirstOrDefault());
            }
            catch (Exception ex)
            {
                return new FeedData<Shelf>(new PagedData<Shelf>.Single(
                    () => Task.FromResult<IReadOnlyList<Shelf>>(new[] { Shelf.Error(ex.Message) })));
            }
        });
    }

    /// <summary>Delegates to the owning/first extension that can load the track (F06).</summary>
    public async Task<Track> LoadTrack(string id)
    {
        foreach (var ext in _musicExtensions.Where(e => e.Metadata.Id != UnifiedId))
        {
            try { return await ext.LoadTrack(id); }
            catch (EchoException) { /* try next extension */ }
        }
        throw new EchoException($"Track not found in any extension: {id}");
    }

    /// <summary>Delegates stream resolution to music extensions in order (F06).</summary>
    public async Task<LoadedStreamable> LoadStreamableMedia(Streamable s)
    {
        string? lastError = null;
        foreach (var ext in _musicExtensions.Where(e => e.Metadata.Id != UnifiedId))
        {
            try { return await ext.LoadStreamableMedia(s); }
            catch (Exception ex)
            {
                lastError = $"{ext.Metadata.Name}: {ex.Message}";
                /* try next extension */
            }
        }
        throw ClientException.NotSupported("No extension can resolve this streamable"
            + (lastError is null ? "" : $" (last error: {lastError})"));
    }
    public async Task<Album> LoadAlbum(string id)
    {
        foreach (var ext in _musicExtensions.Where(e => e.Metadata.Id != UnifiedId))
        {
            try { return await ext.LoadAlbum(id); }
            catch (EchoException) { /* try next */ }
        }
        throw new EchoException($"Album not found: {id}");
    }

    public async Task<Feed<Track>> LoadAlbumTracks(string id)
    {
        foreach (var ext in _musicExtensions.Where(e => e.Metadata.Id != UnifiedId))
        {
            try { return await ext.LoadAlbumTracks(id); }
            catch (EchoException) { /* try next */ }
        }
        throw ClientException.NotSupported("AlbumTracks");
    }

    public async Task<Artist> LoadArtist(string id)
    {
        foreach (var ext in _musicExtensions.Where(e => e.Metadata.Id != UnifiedId))
        {
            try { return await ext.LoadArtist(id); }
            catch (EchoException) { /* try next */ }
        }
        throw new EchoException($"Artist not found: {id}");
    }

    public async Task<Feed<Shelf>> LoadArtistFeed(string id)
    {
        foreach (var ext in _musicExtensions.Where(e => e.Metadata.Id != UnifiedId))
        {
            try { return await ext.LoadArtistFeed(id); }
            catch (EchoException) { /* try next */ }
        }
        throw ClientException.NotSupported("ArtistFeed");
    }

    public Task LaunchRadio(EchoMediaItem item) => Task.CompletedTask;
    public async Task<IReadOnlyList<Track>> LoadRadioTracks(Radio radio)
    {
        var liked = await GetFlaggedTracks("liked");
        return liked.Count > 0 ? liked : await GetHistory();
    }

    // --- Editable playlists (Unified DB) ---
    public async Task<IReadOnlyList<Playlist>> ListEditablePlaylists()
    {
        await _gate.WaitAsync();
        try
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT id,title,description,cover,privacy," +
                "(SELECT COUNT(*) FROM playlist_tracks WHERE playlist_id = playlists.id) FROM playlists ORDER BY title";
            var list = new List<Playlist>();
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                list.Add(new Playlist
                {
                    Id = r.GetString(0), Title = r.GetString(1),
                    Description = r.IsDBNull(2) ? null : r.GetString(2),
                    Cover = r.IsDBNull(3) ? null : r.GetString(3),
                    Privacy = r.IsDBNull(4) ? null : r.GetString(4),
                    TrackCount = r.GetInt64(5),
                    Subtitle = r.GetInt64(5) == 1 ? "1 song" : $"{r.GetInt64(5)} songs",
                    IsEditable = true,
                    Extras = new() { ["extension_id"] = UnifiedId },
                });
            }
            return list;
        }
        finally { _gate.Release(); }
    }

    public async Task<string> CreatePlaylist(string title, string? description = null)
    {
        var id = "playlist:" + Guid.NewGuid().ToString("N");
        await _gate.WaitAsync();
        try
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "INSERT INTO playlists(id,title,description) VALUES($i,$t,$d)";
            cmd.Parameters.AddWithValue("$i", id);
            cmd.Parameters.AddWithValue("$t", title);
            cmd.Parameters.AddWithValue("$d", (object?)description ?? DBNull.Value);
            cmd.ExecuteNonQuery();
            return id;
        }
        finally { _gate.Release(); }
    }

    public async Task DeletePlaylist(string id)
    {
        await _gate.WaitAsync();
        try
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "DELETE FROM playlists WHERE id=$i";
            cmd.Parameters.AddWithValue("$i", id);
            cmd.ExecuteNonQuery();
            using var cmd2 = _db.CreateCommand();
            cmd2.CommandText = "DELETE FROM playlist_tracks WHERE playlist_id=$i";
            cmd2.Parameters.AddWithValue("$i", id);
            cmd2.ExecuteNonQuery();
        }
        finally { _gate.Release(); }
    }

    public async Task EditPlaylistMetadata(string id, string title, string? description)
    {
        await _gate.WaitAsync();
        try
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "UPDATE playlists SET title=$t,description=$d WHERE id=$i";
            cmd.Parameters.AddWithValue("$t", title);
            cmd.Parameters.AddWithValue("$d", (object?)description ?? DBNull.Value);
            cmd.Parameters.AddWithValue("$i", id);
            cmd.ExecuteNonQuery();
        }
        finally { _gate.Release(); }
    }

    private async Task<List<Track>> ReadPlaylistTracks(string id)
    {
        await _gate.WaitAsync();
        try
        {
            using var cmd = _db.CreateCommand();
            cmd.CommandText = "SELECT track_json FROM playlist_tracks WHERE playlist_id=$i ORDER BY position";
            cmd.Parameters.AddWithValue("$i", id);
            var list = new List<Track>();
            using var r = cmd.ExecuteReader();
            while (r.Read())
            {
                var t = JsonSerializer.Deserialize<Track>(r.GetString(0), JsonOpts);
                if (t is not null) list.Add(t);
            }
            return list;
        }
        finally { _gate.Release(); }
    }

    private async Task WritePlaylistTracks(string id, IReadOnlyList<Track> tracks)
    {
        await _gate.WaitAsync();
        try
        {
            using (var del = _db.CreateCommand())
            {
                del.CommandText = "DELETE FROM playlist_tracks WHERE playlist_id=$i";
                del.Parameters.AddWithValue("$i", id);
                del.ExecuteNonQuery();
            }
            for (int i = 0; i < tracks.Count; i++)
            {
                using var cmd = _db.CreateCommand();
                cmd.CommandText = "INSERT INTO playlist_tracks(playlist_id,position,track_json) VALUES($i,$p,$t)";
                cmd.Parameters.AddWithValue("$i", id);
                cmd.Parameters.AddWithValue("$p", i);
                cmd.Parameters.AddWithValue("$t", JsonSerializer.Serialize(tracks[i], JsonOpts));
                cmd.ExecuteNonQuery();
            }
        }
        finally { _gate.Release(); }
    }

    public async Task AddTracksToPlaylist(string id, IReadOnlyList<Track> tracks)
    {
        var current = await ReadPlaylistTracks(id);
        current.AddRange(tracks);
        await WritePlaylistTracks(id, current);
    }

    public async Task RemoveTracksFromPlaylist(string id, IReadOnlyList<Track> tracks)
    {
        var remove = tracks.Select(t => t.Id).ToHashSet();
        var current = (await ReadPlaylistTracks(id)).Where(t => !remove.Contains(t.Id)).ToList();
        await WritePlaylistTracks(id, current);
    }

    public async Task MoveTrackInPlaylist(string id, int from, int to)
    {
        var list = await ReadPlaylistTracks(id);
        if (from < 0 || to < 0 || from >= list.Count || to >= list.Count) return;
        (list[from], list[to]) = (list[to], list[from]);
        await WritePlaylistTracks(id, list);
    }

    public Task<Playlist> LoadPlaylist(string id) =>
        ListEditablePlaylists().ContinueWith(t =>
            t.Result.FirstOrDefault(p => p.Id == id) ?? throw new EchoException($"Playlist not found: {id}"));

    public async Task<Feed<Track>> LoadPlaylistTracks(string id)
    {
        // Local Unified playlists have ids "playlist:{guid}" (sqlite-backed).
        // Anything else (e.g. "spotify:playlist:...") belongs to a provider:
        // delegate to it instead of reading the local DB (which is empty).
        if (!id.StartsWith("playlist:", StringComparison.Ordinal))
        {
            var colon = id.IndexOf(':');
            if (colon > 0)
            {
                var extId = id[..colon];
                var ext = _musicExtensions.FirstOrDefault(e => e.Metadata.Id == extId);
                if (ext is not null) return await ext.LoadPlaylistTracks(id);
            }
        }
        return new Feed<Track>(
            new[] { new Tab("tracks", "Tracks") },
            _ => Task.FromResult(new FeedData<Track>(new PagedData<Track>.Single(async () => await ReadPlaylistTracks(id)))));
    }

    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNameCaseInsensitive = true };
    public void Dispose() { _db.Dispose(); _gate.Dispose(); }
}
