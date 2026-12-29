using System.Globalization;
using System.Text.Json;
using Echo.Core.Clients;
using Echo.Core.Helpers;
using Echo.Core.Models;

namespace Echo.Core.Extensions;

/// <summary>
/// Windows-native example music extension (F03/F04/F06): searches the public
/// iTunes Search API (https://itunes.apple.com/search — no API key, no
/// credentials) and plays the 30-second preview streams Apple serves in
/// <c>previewUrl</c>. This is NOT an Android parity feature: it exists so the
/// Windows build has one real, working network music source out of the box,
/// written against the same <see cref="IMusicExtensionClient"/> contract that
/// ported Android extensions must implement. Full-track streaming requires a
/// real extension rewrite (see docs/ECHO_KNOWN_ISSUES.md F15).
/// </summary>
public sealed class ItunesPreviewExtension : IMusicExtensionClient
{
    public const string ExtensionId = "itunes-preview";
    public const string SearchEndpoint = "https://itunes.apple.com/search";
    public const string LookupEndpoint = "https://itunes.apple.com/lookup";

    private readonly HttpClient _http;

    public ItunesPreviewExtension(HttpClient? http = null)
    {
        _http = http ?? new HttpClient();
        Metadata = new ExtensionMetadata
        {
            ClassName = "Echo.Core.Extensions.ItunesPreviewExtension",
            Path = "builtin://itunes-preview",
            Type = ExtensionType.Music,
            Id = ExtensionId,
            Name = "iTunes Store (previews)",
            Version = "windows-1.0",
            Description = "Searches the iTunes Store catalog and plays 30-second previews. No account needed.",
            Author = "Echo for Windows (builtin example)",
            AuthorUrl = "https://www.apple.com/itunes/",
            IsEnabled = true,
        };
    }

    public ExtensionMetadata Metadata { get; }
    public bool SupportsSearchFeed => true;
    public bool SupportsQuickSearch => true;
    public bool SupportsRadio => true;

    public async Task<IReadOnlyList<Track>> SearchTracksAsync(string query)
    {
        var url = $"{SearchEndpoint}?term={Uri.EscapeDataString(query)}&media=music&entity=song&limit=50";
        var json = await _http.GetStringAsync(url);
        return ParseSearchJson(json);
    }

    /// <summary>Parses an iTunes Search/Lookup response body (unit-testable without network).</summary>
    public static IReadOnlyList<Track> ParseSearchJson(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var results = new List<Track>();
        if (!doc.RootElement.TryGetProperty("results", out var arr) || arr.ValueKind != JsonValueKind.Array)
            return results;
        foreach (var item in arr.EnumerateArray())
        {
            if (!item.TryGetProperty("trackId", out var idProp)) continue;
            var trackId = idProp.GetInt64().ToString(CultureInfo.InvariantCulture);
            string S(string name) => item.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String
                ? p.GetString() ?? "" : "";
            long L(string name) => item.TryGetProperty(name, out var p) && p.TryGetInt64(out var v) ? v : 0;

            var preview = S("previewUrl");
            var artwork = S("artworkUrl100").Replace("100x100bb", "600x600bb");
            var artistId = L("artistId");
            var collectionId = L("collectionId");

            var track = new Track
            {
                Id = "itunes:track:" + trackId,
                Title = S("trackName"),
                Cover = artwork.Length > 0 ? artwork : null,
                Background = artwork.Length > 0 ? artwork : null,
                DurationMs = L("trackTimeMillis") > 0 ? L("trackTimeMillis") : null,
                Artists = new List<Artist>
                {
                    new()
                    {
                        Id = artistId > 0 ? "itunes:artist:" + artistId.ToString(CultureInfo.InvariantCulture) : "itunes:artist:" + S("artistName"),
                        Title = S("artistName"),
                    },
                },
                Album = collectionId > 0 || S("collectionName").Length > 0
                    ? new Album
                    {
                        Id = "itunes:album:" + collectionId.ToString(CultureInfo.InvariantCulture),
                        Title = S("collectionName"),
                        Cover = artwork.Length > 0 ? artwork : null,
                    }
                    : null,
                ReleaseDate = S("releaseDate"),
                Genres = S("primaryGenreName").Length > 0 ? new List<string> { S("primaryGenreName") } : new List<string>(),
                Streamables = string.IsNullOrWhiteSpace(preview)
                    ? new List<Streamable>()
                    : new List<Streamable> { new Streamable(preview, 0, StreamableMediaType.Server, "30s preview") },
                Subtitle = S("artistName"),
                Extras = new Dictionary<string, string> { ["extension_id"] = ExtensionId },
            };
            results.Add(track);
        }
        return results;
    }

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
        var numericId = id.Replace("itunes:track:", "");
        var url = $"{LookupEndpoint}?id={Uri.EscapeDataString(numericId)}";
        var json = await _http.GetStringAsync(url);
        var tracks = ParseSearchJson(json);
        return tracks.FirstOrDefault() ?? throw new EchoException($"Track not found: {id}");
    }

    public Task<LoadedStreamable> LoadStreamableMedia(Streamable streamable)
    {
        if (!streamable.Id.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            throw ClientException.NotSupported("iTunes extension only resolves preview URLs");
        return Task.FromResult(new LoadedStreamable(
            StreamableMediaType.Server, new[] { new StreamableSource(streamable.Id) }));
    }

    private static string NumericId(string id) =>
        id[(id.LastIndexOf(':') + 1)..];

    private async Task<IReadOnlyList<Track>> LookupSongsAsync(string numericId)
    {
        var url = $"{LookupEndpoint}?id={Uri.EscapeDataString(numericId)}&entity=song&limit=200";
        var json = await _http.GetStringAsync(url);
        return ParseSearchJson(json);
    }

    public async Task<Album> LoadAlbum(string id)
    {
        var tracks = await LookupSongsAsync(NumericId(id));
        return tracks.FirstOrDefault()?.Album
            ?? throw new EchoException($"Album not found: {id}");
    }

    public Task<Feed<Track>> LoadAlbumTracks(string id) => Task.FromResult(new Feed<Track>(
        new[] { new Tab("tracks", "Tracks") },
        _ => Task.FromResult(new FeedData<Track>(new PagedData<Track>.Single(
            () => LookupSongsAsync(NumericId(id)))))));

    public async Task<Artist> LoadArtist(string id)
    {
        var tracks = await LookupSongsAsync(NumericId(id));
        return tracks.FirstOrDefault()?.Artists.FirstOrDefault()
            ?? throw new EchoException($"Artist not found: {id}");
    }

    public Task<Feed<Shelf>> LoadArtistFeed(string id) => Task.FromResult(new Feed<Shelf>(
        new[] { new Tab("tracks", "Tracks") },
        _ => Task.FromResult(new FeedData<Shelf>(new PagedData<Shelf>.Single(async () =>
        {
            var tracks = await LookupSongsAsync(NumericId(id));
            return (IReadOnlyList<Shelf>)new[] { Shelf.ListsOfTracks("Tracks", tracks) };
        })))));

    public Task LaunchRadio(EchoMediaItem item) => Task.CompletedTask;

    public async Task<IReadOnlyList<Track>> LoadRadioTracks(Radio radio)
    {
        // "Radio" = more songs by the same artist (search by the radio title).
        return await SearchTracksAsync(radio.Title);
    }
}
