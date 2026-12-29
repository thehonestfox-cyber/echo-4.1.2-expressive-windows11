using System.Globalization;
using System.Text.Json;
using Echo.Core.Clients;
using Echo.Core.Helpers;
using Echo.Core.Models;

namespace Echo.Core.Extensions;

/// <summary>
/// Windows-native music extension (F03/F04/F06): search/charts on the public
/// Deezer API (https://api.deezer.com — no API key, no credentials) and play
/// the 30-second preview MP3s Deezer serves in <c>preview</c> (same preview
/// model as <see cref="ItunesPreviewExtension"/>). This is NOT the Android
/// Deezer extension (which cannot run on Windows); it is a native rewrite
/// against the same <see cref="IMusicExtensionClient"/> contract.
/// </summary>
public sealed class DeezerPreviewExtension : IMusicExtensionClient
{
    public const string ExtensionId = "deezer-preview";
    public const string ApiBase = "https://api.deezer.com";

    private readonly HttpClient _http;

    public DeezerPreviewExtension(HttpClient? http = null)
    {
        _http = http ?? new HttpClient();
        Metadata = new ExtensionMetadata
        {
            ClassName = "Echo.Core.Extensions.DeezerPreviewExtension",
            Path = "builtin://deezer-preview",
            Type = ExtensionType.Music,
            Id = ExtensionId,
            Name = "Deezer (previews)",
            Version = "windows-1.0",
            Description = "Searches the Deezer catalog and charts; plays 30-second previews. No account needed.",
            Author = "Echo for Windows (builtin)",
            AuthorUrl = "https://www.deezer.com/",
            IsEnabled = true,
        };
    }

    public ExtensionMetadata Metadata { get; }
    public bool SupportsHomeFeed => true;
    public bool SupportsSearchFeed => true;
    public bool SupportsQuickSearch => true;
    public bool SupportsRadio => true;

    public async Task<IReadOnlyList<Track>> SearchTracksAsync(string query)
    {
        var url = $"{ApiBase}/search?q={Uri.EscapeDataString(query)}&limit=50";
        return ParseSearchJson(await _http.GetStringAsync(url));
    }

    /// <summary>Parses a Deezer list response ({data:[...]}) — unit-testable without network.</summary>
    public static IReadOnlyList<Track> ParseSearchJson(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var results = new List<Track>();
        if (!doc.RootElement.TryGetProperty("data", out var arr) || arr.ValueKind != JsonValueKind.Array)
            return results;
        foreach (var item in arr.EnumerateArray())
            results.Add(ParseTrack(item));
        return results;
    }

    /// <summary>Maps one Deezer track object to a <see cref="Track"/>.</summary>
    public static Track ParseTrack(JsonElement t)
    {
        string S(JsonElement e, string name) =>
            e.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() ?? "" : "";
        long L(JsonElement e, string name) =>
            e.TryGetProperty(name, out var p) && p.TryGetInt64(out var v) ? v : 0;

        var id = L(t, "id").ToString(CultureInfo.InvariantCulture);
        var preview = S(t, "preview");

        Artist? artist = null;
        if (t.TryGetProperty("artist", out var a) && a.ValueKind == JsonValueKind.Object)
        {
            var aid = L(a, "id");
            artist = new Artist
            {
                Id = aid > 0 ? "deezer:artist:" + aid.ToString(CultureInfo.InvariantCulture) : "deezer:artist:" + S(a, "name"),
                Title = S(a, "name"),
            };
        }

        Album? album = null;
        if (t.TryGetProperty("album", out var al) && al.ValueKind == JsonValueKind.Object
            && (L(al, "id") > 0 || S(al, "title").Length > 0))
        {
            var cover = S(al, "cover_big");
            if (cover.Length == 0) cover = S(al, "cover_medium");
            album = new Album
            {
                Id = "deezer:album:" + L(al, "id").ToString(CultureInfo.InvariantCulture),
                Title = S(al, "title"),
                Cover = cover.Length > 0 ? cover : null,
            };
        }

        return new Track
        {
            Id = "deezer:track:" + id,
            Title = S(t, "title"),
            Cover = album?.Cover,
            Background = album?.Cover,
            DurationMs = L(t, "duration") > 0 ? L(t, "duration") * 1000 : null,
            Artists = artist is null ? new List<Artist>() : new List<Artist> { artist },
            Album = album,
            Streamables = string.IsNullOrWhiteSpace(preview)
                ? new List<Streamable>()
                : new List<Streamable> { new Streamable(preview, 0, StreamableMediaType.Server, "30s preview") },
            Subtitle = artist?.Title ?? "",
            Extras = new Dictionary<string, string> { ["extension_id"] = ExtensionId },
        };
    }

    public Task<Feed<Shelf>> LoadHomeFeed() => Task.FromResult(new Feed<Shelf>(
        new[] { new Tab("top", "Top") },
        _ => Task.FromResult(new FeedData<Shelf>(new PagedData<Shelf>.Single(async () =>
        {
            var json = await _http.GetStringAsync($"{ApiBase}/chart/0/tracks?limit=30");
            return (IReadOnlyList<Shelf>)new[] { Shelf.ListsOfTracks("Deezer Top", ParseSearchJson(json)) };
        })))));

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

    public async Task<Track> LoadTrack(string id)
    {
        var json = await _http.GetStringAsync($"{ApiBase}/track/{NumericId(id)}");
        using var doc = JsonDocument.Parse(json);
        return ParseTrack(doc.RootElement);
    }

    public Task<LoadedStreamable> LoadStreamableMedia(Streamable streamable)
    {
        if (!streamable.Id.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            throw ClientException.NotSupported("Deezer extension only resolves preview URLs");
        return Task.FromResult(new LoadedStreamable(
            StreamableMediaType.Server, new[] { new StreamableSource(streamable.Id) }));
    }

    private static string NumericId(string id) => id[(id.LastIndexOf(':') + 1)..];

    public async Task<Album> LoadAlbum(string id)
    {
        var json = await _http.GetStringAsync($"{ApiBase}/album/{NumericId(id)}");
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        string S(string n) => root.TryGetProperty(n, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() ?? "" : "";
        var cover = S("cover_big");
        if (cover.Length == 0) cover = S("cover_medium");
        return new Album
        {
            Id = "deezer:album:" + NumericId(id),
            Title = S("title"),
            Cover = cover.Length > 0 ? cover : null,
        };
    }

    public Task<Feed<Track>> LoadAlbumTracks(string id) => Task.FromResult(new Feed<Track>(
        new[] { new Tab("tracks", "Tracks") },
        _ => Task.FromResult(new FeedData<Track>(new PagedData<Track>.Single(async () =>
        {
            var json = await _http.GetStringAsync($"{ApiBase}/album/{NumericId(id)}");
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("tracks", out var tracks)
                && tracks.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Array)
            {
                var list = new List<Track>();
                foreach (var item in data.EnumerateArray())
                    list.Add(ParseTrack(item));
                return (IReadOnlyList<Track>)list;
            }
            return (IReadOnlyList<Track>)Array.Empty<Track>();
        })))));

    public async Task<Artist> LoadArtist(string id)
    {
        var json = await _http.GetStringAsync($"{ApiBase}/artist/{NumericId(id)}");
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        string S(string n) => root.TryGetProperty(n, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() ?? "" : "";
        var picture = S("picture_big");
        if (picture.Length == 0) picture = S("picture_medium");
        return new Artist
        {
            Id = "deezer:artist:" + NumericId(id),
            Title = S("name"),
            Cover = picture.Length > 0 ? picture : null,
        };
    }

    public Task<Feed<Shelf>> LoadArtistFeed(string id) => Task.FromResult(new Feed<Shelf>(
        new[] { new Tab("tracks", "Tracks") },
        _ => Task.FromResult(new FeedData<Shelf>(new PagedData<Shelf>.Single(async () =>
        {
            var json = await _http.GetStringAsync($"{ApiBase}/artist/{NumericId(id)}/top?limit=50");
            return (IReadOnlyList<Shelf>)new[] { Shelf.ListsOfTracks("Top tracks", ParseSearchJson(json)) };
        })))));

    public Task LaunchRadio(EchoMediaItem item) => Task.CompletedTask;

    public async Task<IReadOnlyList<Track>> LoadRadioTracks(Radio radio)
        => await SearchTracksAsync(radio.Title);
}
