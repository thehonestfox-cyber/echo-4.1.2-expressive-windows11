using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Echo.Core.Clients;
using Echo.Core.Helpers;
using Echo.Core.Models;

namespace Echo.Core.Extensions;

/// <summary>
/// Windows-native YouTube Music extension (F03/F04/F06) via the public
/// InnerTube WEB_REMIX endpoints (search/browse/player) — the same API
/// surface the official web app uses, no account needed for metadata.
/// Audio URLs come from the player response; formats that YouTube only
/// serves ciphered (and streams gated by PO tokens) cannot be resolved,
/// which is reported explicitly instead of failing obscurely.
/// This is a native rewrite, NOT the Android YouTube Music extension
/// (whose .eapk/DEX package cannot run on Windows).
/// </summary>
public sealed class YoutubeMusicExtension : IMusicExtensionClient
{
    public const string ExtensionId = "ytmusic";
    public const string ApiBase = "https://music.youtube.com/youtubei/v1";

    // Public WEB_REMIX web-client key, baked into music.youtube.com's own JS
    // bundle (the key every Innertube web client uses; not a private secret).
    private const string ApiKey = "AIzaSyC9XL3ZjWddXya6X74dJoCTL-WHUADvMH4";
    private const string ClientVersion = "1.20241127.01.00";

    // Ordered by preference: index is the rank (lower = preferred).
    private static readonly long[] AudioItagPreference = { 251, 140, 256, 258, 249, 250, 139 };
    private static readonly Regex DurationRe = new(@"^(\d+):([0-5]\d)(?::([0-5]\d))?$", RegexOptions.Compiled);
    private static readonly string[] TypeLabels = { "Song", "Video", "Podcast", "Profile", "Artist", "Album", "Playlist", "EP", "Single" };

    private readonly HttpClient _http;

    public YoutubeMusicExtension(HttpClient? http = null)
    {
        _http = http ?? new HttpClient();
        if (http is null)
        {
            _http.DefaultRequestHeaders.UserAgent.ParseAdd(
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36");
        }
        Metadata = new ExtensionMetadata
        {
            ClassName = "Echo.Core.Extensions.YoutubeMusicExtension",
            Path = "builtin://ytmusic",
            Type = ExtensionType.Music,
            Id = ExtensionId,
            Name = "YouTube Music",
            Version = "windows-1.0",
            Description = "Searches YouTube Music and streams its audio where YouTube serves direct formats (some streams may be blocked by YouTube bot checks). No account needed.",
            Author = "Echo for Windows (builtin)",
            AuthorUrl = "https://music.youtube.com/",
            IsEnabled = true,
        };
    }

    public ExtensionMetadata Metadata { get; }
    public bool SupportsSearchFeed => true;
    public bool SupportsQuickSearch => true;
    public bool SupportsRadio => true;

    // ---------- HTTP helpers ----------

    private static JsonObject ClientContext() => new()
    {
        ["client"] = new JsonObject
        {
            ["clientName"] = "WEB_REMIX",
            ["clientVersion"] = ClientVersion,
            ["hl"] = "en",
            ["gl"] = "US",
            ["platform"] = "DESKTOP",
        },
    };

    private async Task<string> PostJsonAsync(string endpoint, JsonObject body)
    {
        var url = $"{ApiBase}/{endpoint}?key={ApiKey}&prettyPrint=false";
        using var content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        var resp = await _http.PostAsync(url, content);
        resp.EnsureSuccessStatusCode();
        return await resp.Content.ReadAsStringAsync();
    }

    // ---------- Search ----------

    public async Task<IReadOnlyList<Track>> SearchTracksAsync(string query)
    {
        var body = new JsonObject { ["context"] = ClientContext(), ["query"] = query };
        return ParseSearchJson(await PostJsonAsync("search", body));
    }

    /// <summary>
    /// Extracts every song-like item (watchEndpoint videoId) from a search
    /// response. Tolerant structural walk: finds all
    /// musicResponsiveListItemRenderer nodes wherever they appear.
    /// Unit-testable without network.
    /// </summary>
    public static IReadOnlyList<Track> ParseSearchJson(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var results = new List<Track>();
        var seen = new HashSet<string>();
        foreach (var item in FindListItems(doc.RootElement))
        {
            if (ParseListItem(item) is { } track && seen.Add(track.Id))
                results.Add(track);
        }
        return results;
    }

    private static IEnumerable<JsonElement> FindListItems(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Object)
        {
            if (root.TryGetProperty("musicResponsiveListItemRenderer", out var renderer)
                && renderer.ValueKind == JsonValueKind.Object)
            {
                yield return renderer;
            }
            foreach (var prop in root.EnumerateObject())
                foreach (var found in FindListItems(prop.Value))
                    yield return found;
        }
        else if (root.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in root.EnumerateArray())
                foreach (var found in FindListItems(el))
                    yield return found;
        }
    }

    /// <summary>Parses one musicResponsiveListItemRenderer into a Track (null if no videoId).</summary>
    public static Track? ParseListItem(JsonElement r)
    {
        string S(JsonElement e, string n) =>
            e.TryGetProperty(n, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() ?? "" : "";

        // flexColumns: list of columns, each column's runs carry text + optional navigation.
        var columns = new List<List<JsonElement>>();
        if (r.TryGetProperty("flexColumns", out var flex) && flex.ValueKind == JsonValueKind.Array)
        {
            foreach (var col in flex.EnumerateArray())
            {
                var runs = new List<JsonElement>();
                if (col.TryGetProperty("musicResponsiveListItemFlexColumnRenderer", out var cr)
                    && cr.TryGetProperty("text", out var text)
                    && text.TryGetProperty("runs", out var runsArr) && runsArr.ValueKind == JsonValueKind.Array)
                {
                    foreach (var run in runsArr.EnumerateArray()) runs.Add(run);
                }
                columns.Add(runs);
            }
        }

        string? videoId = FindWatchVideoId(r);
        if (columns.Count == 0 || string.IsNullOrEmpty(videoId)) return null;

        string ColText(int i) => i < columns.Count ? string.Concat(columns[i].Select(run => S(run, "text"))) : "";
        string title = ColText(0).Trim();
        if (title.Length == 0) return null;

        // Artists: browse-endpoint runs (UC...) outside column 0; album: MPREb/OLAK browse runs.
        var artists = new List<Artist>();
        Album? album = null;
        long? durationMs = null;
        for (int ci = 1; ci < columns.Count; ci++)
        {
            foreach (var run in columns[ci])
            {
                var txt = S(run, "text");
                if (txt.Length == 0 || txt == " • ") continue;
                var browseId = run.TryGetProperty("navigationEndpoint", out var nav)
                    && nav.TryGetProperty("browseEndpoint", out var be) ? S(be, "browseId") : "";
                if (browseId.StartsWith("MPREb", StringComparison.Ordinal)
                    || browseId.StartsWith("OLAK", StringComparison.Ordinal))
                {
                    album ??= new Album { Id = "ytmusic:album:" + browseId, Title = txt.Trim() };
                }
                else if (browseId.Length > 0)
                {
                    artists.Add(new Artist { Id = "ytmusic:artist:" + browseId, Title = txt.Trim() });
                }
                else if (DurationRe.Match(txt.Trim()) is { Success: true } m)
                {
                    durationMs = ParseDurationMs(m);
                }
                else if (ci == 1 && artists.Count == 0 && !TypeLabels.Contains(txt.Trim(), StringComparer.OrdinalIgnoreCase)
                         && durationMs is null && txt.Trim() != "•")
                {
                    // Plain-text artist column (no navigation): keep as fallback artist.
                    artists.Add(new Artist { Id = "ytmusic:artist:" + txt.Trim(), Title = txt.Trim() });
                }
            }
        }

        // Cover: largest thumbnail of the item.
        string? cover = null;
        if (r.TryGetProperty("thumbnail", out var th)
            && th.TryGetProperty("musicThumbnailRenderer", out var mtr)
            && mtr.TryGetProperty("thumbnail", out var thumb)
            && thumb.TryGetProperty("thumbnails", out var thumbs) && thumbs.ValueKind == JsonValueKind.Array)
        {
            string? best = null;
            long bestArea = -1;
            foreach (var t in thumbs.EnumerateArray())
            {
                var url = S(t, "url");
                long w = t.TryGetProperty("width", out var wp) && wp.TryGetInt64(out var wv) ? wv : 0;
                long h = t.TryGetProperty("height", out var hp) && hp.TryGetInt64(out var hv) ? hv : 0;
                if (url.Length > 0 && w * h >= bestArea) { bestArea = w * h; best = url; }
            }
            cover = best;
        }

        return new Track
        {
            Id = "ytmusic:" + videoId,
            Title = title,
            Cover = cover,
            Background = cover,
            DurationMs = durationMs,
            Artists = artists,
            Album = album,
            Streamables = new List<Streamable>
            {
                new("ytmusic:" + videoId, 0, StreamableMediaType.Server, "YouTube Music"),
            },
            Subtitle = string.Join(", ", artists.Select(a => a.Title)),
            Extras = new Dictionary<string, string> { ["extension_id"] = ExtensionId },
        };
    }

    private static string? FindWatchVideoId(JsonElement r)
    {
        // Item-level navigation first, then any run's watch navigation.
        if (r.TryGetProperty("navigationEndpoint", out var nav)
            && nav.TryGetProperty("watchEndpoint", out var we)
            && we.TryGetProperty("videoId", out var vid) && vid.ValueKind == JsonValueKind.String)
            return vid.GetString();

        string? found = null;
        void Walk(JsonElement e)
        {
            if (found is not null) return;
            if (e.ValueKind == JsonValueKind.Object)
            {
                if (e.TryGetProperty("watchEndpoint", out var w)
                    && w.TryGetProperty("videoId", out var v) && v.ValueKind == JsonValueKind.String)
                {
                    found = v.GetString();
                    return;
                }
                foreach (var p in e.EnumerateObject()) Walk(p.Value);
            }
            else if (e.ValueKind == JsonValueKind.Array)
            {
                foreach (var el in e.EnumerateArray()) Walk(el);
            }
        }
        if (r.TryGetProperty("flexColumns", out var flex)) Walk(flex);
        return found;
    }

    private static long ParseDurationMs(Match m)
    {
        // "m:ss" or "h:mm:ss"
        if (m.Groups[3].Success)
            return ((long.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) * 3600)
                  + long.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) * 60
                  + long.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture)) * 1000;
        return ((long.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) * 60)
              + long.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)) * 1000;
    }

    // ---------- Player ----------

    public async Task<Track> LoadTrack(string id)
    {
        var videoId = StripPrefix(id);
        var body = new JsonObject { ["context"] = ClientContext(), ["videoId"] = videoId };
        var json = await PostJsonAsync("player", body);
        return ParsePlayerDetails(json, videoId);
    }

    /// <summary>Parses player videoDetails into a Track. Unit-testable without network.</summary>
    public static Track ParsePlayerDetails(string json, string videoId)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        string S(string n) => root.TryGetProperty("videoDetails", out var vd)
            && vd.TryGetProperty(n, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() ?? "" : "";

        string? cover = null;
        if (root.TryGetProperty("videoDetails", out var details)
            && details.TryGetProperty("thumbnail", out var th)
            && th.TryGetProperty("thumbnails", out var thumbs) && thumbs.ValueKind == JsonValueKind.Array)
        {
            foreach (var t in thumbs.EnumerateArray())
                if (t.TryGetProperty("url", out var u) && u.ValueKind == JsonValueKind.String)
                    cover = u.GetString();
        }

        long? durationMs = null;
        if (root.TryGetProperty("videoDetails", out var d2)
            && d2.TryGetProperty("lengthSeconds", out var ls)
            && long.TryParse(ls.ValueKind == JsonValueKind.String ? ls.GetString() : ls.ToString(),
                NumberStyles.Integer, CultureInfo.InvariantCulture, out var secs) && secs > 0)
            durationMs = secs * 1000;

        var author = S("author");
        return new Track
        {
            Id = "ytmusic:" + videoId,
            Title = S("title"),
            Cover = cover,
            Background = cover,
            DurationMs = durationMs,
            Artists = author.Length > 0
                ? new List<Artist> { new() { Id = "ytmusic:artist:" + author, Title = author } }
                : new List<Artist>(),
            Streamables = new List<Streamable>
            {
                new("ytmusic:" + videoId, 0, StreamableMediaType.Server, "YouTube Music"),
            },
            Subtitle = author,
            Extras = new Dictionary<string, string> { ["extension_id"] = ExtensionId },
        };
    }

    /// <summary>
    /// Picks the best direct audio format URL from a player response.
    /// Throws when only ciphered formats exist (signature deciphering /
    /// PO-token gated) — surfaced honestly instead of a silent failure.
    /// Unit-testable without network.
    /// </summary>
    public static string ParsePlayerAudioUrl(string json, string videoId)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("streamingData", out var sd)
            || !sd.TryGetProperty("adaptiveFormats", out var formats) || formats.ValueKind != JsonValueKind.Array)
            throw new EchoException($"YouTube Music returned no streaming formats for '{videoId}'");

        string? bestUrl = null;
        long bestRank = long.MaxValue;
        bool anyAudio = false;
        foreach (var f in formats.EnumerateArray())
        {
            var mime = f.TryGetProperty("mimeType", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString() ?? "" : "";
            if (!mime.StartsWith("audio/", StringComparison.Ordinal)) continue;
            anyAudio = true;
            if (!f.TryGetProperty("url", out var u) || u.ValueKind != JsonValueKind.String) continue; // ciphered: skip
            var url = u.GetString();
            if (string.IsNullOrEmpty(url)) continue;
            long itag = f.TryGetProperty("itag", out var it) && it.TryGetInt64(out var iv) ? iv : -1;
            int prefIdx = Array.IndexOf(AudioItagPreference, itag);
            long rank = prefIdx >= 0 ? prefIdx : 100 + itag;
            if (rank < bestRank) { bestRank = rank; bestUrl = url; }
        }

        return bestUrl ?? throw new EchoException(anyAudio
            ? $"YouTube Music serves only ciphered audio formats for '{videoId}' (signature deciphering / PO token required) — cannot resolve a direct stream URL"
            : $"YouTube Music returned no audio formats for '{videoId}'");
    }

    public async Task<LoadedStreamable> LoadStreamableMedia(Streamable streamable)
    {
        if (streamable.Id.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            return new LoadedStreamable(
                StreamableMediaType.Server, new[] { new StreamableSource(streamable.Id) });

        var videoId = StripPrefix(streamable.Id);
        var body = new JsonObject { ["context"] = ClientContext(), ["videoId"] = videoId };
        var json = await PostJsonAsync("player", body);
        var url = ParsePlayerAudioUrl(json, videoId);
        return new LoadedStreamable(StreamableMediaType.Server, new[] { new StreamableSource(url) });
    }

    private static string StripPrefix(string id) =>
        id.StartsWith("ytmusic:", StringComparison.OrdinalIgnoreCase) ? id["ytmusic:".Length..] : id;

    // ---------- Feeds / browse ----------

    public Task<Feed<Shelf>> LoadSearchFeed(string query) => Task.FromResult(new Feed<Shelf>(
        new[] { new Tab("all", query) },
        async _ => new FeedData<Shelf>(new PagedData<Shelf>.Single(async () =>
        {
            var tracks = await SearchTracksAsync(query);
            return (IReadOnlyList<Shelf>)new[] { Shelf.ListsOfTracks("Songs", tracks) };
        }))));

    public async Task<IReadOnlyList<QuickSearchItem>> LoadQuickSearch(string query)
    {
        var tracks = await SearchTracksAsync(query);
        return tracks.Take(10)
            .Select(t => new QuickSearchItem(t.Id, t.Title, t.Cover, t.Subtitle)).ToList();
    }

    private async Task<string> BrowseAsync(string browseId)
    {
        var body = new JsonObject { ["context"] = ClientContext(), ["browseId"] = browseId };
        return await PostJsonAsync("browse", body);
    }
    /// <summary>Extracts track items from any browse response (album pages, artist top songs).</summary>
    public static IReadOnlyList<Track> ParseBrowseTracks(string json, string? albumId = null, string? albumTitle = null)
    {
        using var doc = JsonDocument.Parse(json);
        var results = new List<Track>();
        var seen = new HashSet<string>();
        foreach (var item in FindListItems(doc.RootElement))
        {
            if (ParseListItem(item) is { } track && seen.Add(track.Id))
            {
                if (albumId is not null && track.Album is null)
                    track = track with { Album = new Album { Id = albumId, Title = albumTitle ?? "", Cover = track.Cover } };
                results.Add(track);
            }
        }
        return results;
    }

    /// <summary>
    /// Reads the musicDetailHeaderRenderer / musicImmersiveHeaderRenderer of a
    /// browse response: (title, cover, artistName, artistBrowseId). Unit-testable.
    /// </summary>
    public static (string Title, string? Cover, string? ArtistName, string? ArtistBrowseId) ParseBrowseHeader(string json)
    {
        using var doc = JsonDocument.Parse(json);
        JsonElement? header = null;
        void Walk(JsonElement e)
        {
            if (header is not null) return;
            if (e.ValueKind == JsonValueKind.Object)
            {
                foreach (var key in new[] { "musicImmersiveHeaderRenderer", "musicDetailHeaderRenderer" })
                    if (e.TryGetProperty(key, out var h) && h.ValueKind == JsonValueKind.Object) { header = h; return; }
                foreach (var p in e.EnumerateObject()) Walk(p.Value);
            }
            else if (e.ValueKind == JsonValueKind.Array)
            {
                foreach (var el in e.EnumerateArray()) Walk(el);
            }
        }
        Walk(doc.RootElement);
        if (header is null) return ("", null, null, null);

        string RunsText(JsonElement e, string prop) =>
            e.TryGetProperty(prop, out var obj) && obj.TryGetProperty("runs", out var runs) && runs.ValueKind == JsonValueKind.Array
                ? string.Concat(runs.EnumerateArray().Select(r =>
                    r.TryGetProperty("text", out var tx) && tx.ValueKind == JsonValueKind.String ? tx.GetString() ?? "" : ""))
                : "";

        var title = RunsText(header.Value, "title").Trim();

        string? cover = null;
        if (header.Value.TryGetProperty("thumbnail", out var th)
            && th.TryGetProperty("musicThumbnailRenderer", out var mtr)
            && mtr.TryGetProperty("thumbnail", out var thumb)
            && thumb.TryGetProperty("thumbnails", out var thumbs) && thumbs.ValueKind == JsonValueKind.Array)
        {
            foreach (var t in thumbs.EnumerateArray())
                if (t.TryGetProperty("url", out var u) && u.ValueKind == JsonValueKind.String)
                    cover = u.GetString();
        }

        string? artistName = null, artistBrowseId = null;
        if (header.Value.TryGetProperty("subtitle", out var sub) && sub.TryGetProperty("runs", out var sruns)
            && sruns.ValueKind == JsonValueKind.Array)
        {
            foreach (var run in sruns.EnumerateArray())
            {
                var txt = run.TryGetProperty("text", out var tx) && tx.ValueKind == JsonValueKind.String ? tx.GetString() ?? "" : "";
                var bid = run.TryGetProperty("navigationEndpoint", out var nav)
                    && nav.TryGetProperty("browseEndpoint", out var be)
                    && be.TryGetProperty("browseId", out var bp) && bp.ValueKind == JsonValueKind.String
                    ? bp.GetString() : null;
                if (bid is not null && bid.StartsWith("UC", StringComparison.Ordinal))
                {
                    artistName = txt.Trim();
                    artistBrowseId = bid;
                    break;
                }
            }
        }
        return (title, cover, artistName, artistBrowseId);
    }

    public async Task<Album> LoadAlbum(string id)
    {
        var browseId = StripPrefix(id).Replace("ytmusic:album:", "");
        var json = await BrowseAsync(browseId);
        var (title, cover, artistName, artistBrowseId) = ParseBrowseHeader(json);
        var tracks = ParseBrowseTracks(json);
        return new Album
        {
            Id = "ytmusic:album:" + browseId,
            Title = title,
            Cover = cover,
            Background = cover,
            TrackCount = tracks.Count > 0 ? tracks.Count : null,
            DurationMs = tracks.Count > 0 ? tracks.Sum(t => t.DurationMs ?? 0) : null,
            Artists = artistName is not null
                ? new List<Artist> { new() { Id = "ytmusic:artist:" + (artistBrowseId ?? artistName), Title = artistName } }
                : new List<Artist>(),
        };
    }

    public Task<Feed<Track>> LoadAlbumTracks(string id) => Task.FromResult(new Feed<Track>(
        new[] { new Tab("tracks", "Tracks") },
        _ => Task.FromResult(new FeedData<Track>(new PagedData<Track>.Single(async () =>
        {
            var browseId = StripPrefix(id).Replace("ytmusic:album:", "");
            var json = await BrowseAsync(browseId);
            var (title, _, _, _) = ParseBrowseHeader(json);
            return ParseBrowseTracks(json, "ytmusic:album:" + browseId, title);
        })))));

    public async Task<Artist> LoadArtist(string id)
    {
        var browseId = StripPrefix(id).Replace("ytmusic:artist:", "");
        var json = await BrowseAsync(browseId);
        var (title, cover, _, _) = ParseBrowseHeader(json);
        return new Artist
        {
            Id = "ytmusic:artist:" + browseId,
            Title = title,
            Cover = cover,
            BackgroundCover = cover,
        };
    }

    public Task<Feed<Shelf>> LoadArtistFeed(string id) => Task.FromResult(new Feed<Shelf>(
        new[] { new Tab("tracks", "Tracks") },
        _ => Task.FromResult(new FeedData<Shelf>(new PagedData<Shelf>.Single(async () =>
        {
            var browseId = StripPrefix(id).Replace("ytmusic:artist:", "");
            var json = await BrowseAsync(browseId);
            var tracks = ParseBrowseTracks(json);
            if (tracks.Count == 0)
            {
                var (title, _, _, _) = ParseBrowseHeader(json);
                if (title.Length > 0) tracks = await SearchTracksAsync(title);
            }
            return (IReadOnlyList<Shelf>)new[] { Shelf.ListsOfTracks("Top tracks", tracks) };
        })))));

    public Task LaunchRadio(EchoMediaItem item) => Task.CompletedTask;

    public async Task<IReadOnlyList<Track>> LoadRadioTracks(Radio radio)
        => await SearchTracksAsync(radio.Title);
}
