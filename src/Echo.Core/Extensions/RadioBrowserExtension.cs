using System.Text.Json;
using Echo.Core.Clients;
using Echo.Core.Helpers;
using Echo.Core.Models;

namespace Echo.Core.Extensions;

/// <summary>
/// Windows-native live-radio extension (F03/F06): stations from the public
/// Radio Browser API (https://www.radio-browser.info — free, no API key; the
/// API requires an identifying User-Agent). Stations play their direct
/// stream URLs. NOT an Android parity feature: a native Windows source
/// against the same <see cref="IMusicExtensionClient"/> contract.
/// </summary>
public sealed class RadioBrowserExtension : IMusicExtensionClient
{
    public const string ExtensionId = "radio-browser";
    public const string ApiBase = "https://www.radio-browser.info/webservice/json";

    private readonly HttpClient _http;

    public RadioBrowserExtension(HttpClient? http = null)
    {
        _http = http ?? new HttpClient();
        if (http is null)
        {
            // Radio Browser API terms require an app-identifying User-Agent.
            _http.DefaultRequestHeaders.UserAgent.ParseAdd(
                "EchoWindows/1.0 (github.com/thehonestfox-cyber/echo-4.1.2-expressive-windows11)");
        }
        Metadata = new ExtensionMetadata
        {
            ClassName = "Echo.Core.Extensions.RadioBrowserExtension",
            Path = "builtin://radio-browser",
            Type = ExtensionType.Music,
            Id = ExtensionId,
            Name = "Radio Browser (live radio)",
            Version = "windows-1.0",
            Description = "Searches 30,000+ live internet radio stations via radio-browser.info and streams them directly.",
            Author = "Echo for Windows (builtin)",
            AuthorUrl = "https://www.radio-browser.info/",
            IsEnabled = true,
        };
    }

    public ExtensionMetadata Metadata { get; }
    public bool SupportsHomeFeed => true;
    public bool SupportsSearchFeed => true;
    public bool SupportsQuickSearch => true;
    public bool SupportsRadio => true;

    public async Task<IReadOnlyList<Track>> SearchStationsAsync(string query)
    {
        var url = $"{ApiBase}/stations/search?name={Uri.EscapeDataString(query)}"
            + "&hidebroken=true&order=votes&reverse=true&limit=50";
        return ParseStationsJson(await _http.GetStringAsync(url));
    }

    /// <summary>Parses a Radio Browser stations array — unit-testable without network.</summary>
    public static IReadOnlyList<Track> ParseStationsJson(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var results = new List<Track>();
        if (doc.RootElement.ValueKind != JsonValueKind.Array)
            return results;
        foreach (var s in doc.RootElement.EnumerateArray())
            results.Add(ParseStation(s));
        return results;
    }

    /// <summary>Maps one Radio Browser station object to a (live) <see cref="Track"/>.</summary>
    public static Track ParseStation(JsonElement s)
    {
        string S(string n) => s.TryGetProperty(n, out var p) && p.ValueKind == JsonValueKind.String
            ? p.GetString() ?? "" : "";
        int I(string n) => s.TryGetProperty(n, out var p) && p.TryGetInt32(out var v) ? v : 0;

        var url = S("url_resolved");
        if (url.Length == 0) url = S("url");
        var country = S("country");
        var language = S("language");
        var codec = S("codec");
        var bitrate = I("bitrate");
        var subtitle = string.Join(" · ",
            new[] { country, language, codec.Length > 0 && bitrate > 0 ? $"{codec} {bitrate} kbps" : codec }
                .Where(x => !string.IsNullOrWhiteSpace(x)));

        return new Track
        {
            Id = "radio:station:" + S("stationuuid"),
            Title = S("name"),
            Cover = S("favicon").Length > 0 ? S("favicon") : null,
            Background = S("favicon").Length > 0 ? S("favicon") : null,
            DurationMs = null, // live stream
            Artists = country.Length > 0
                ? new List<Artist> { new() { Id = "radio:country:" + country, Title = country } }
                : new List<Artist>(),
            Streamables = url.Length == 0
                ? new List<Streamable>()
                : new List<Streamable> { new Streamable(url, bitrate, StreamableMediaType.Server, codec.Length > 0 ? codec : "live") },
            Subtitle = subtitle,
            Extras = new Dictionary<string, string>
            {
                ["extension_id"] = ExtensionId,
                ["stationuuid"] = S("stationuuid"),
                ["tags"] = S("tags"),
                ["homepage"] = S("homepage"),
            },
        };
    }

    public Task<Feed<Shelf>> LoadHomeFeed() => Task.FromResult(new Feed<Shelf>(
        new[] { new Tab("top", "Top") },
        _ => Task.FromResult(new FeedData<Shelf>(new PagedData<Shelf>.Single(async () =>
        {
            var json = await _http.GetStringAsync($"{ApiBase}/stations/topvote/30");
            return (IReadOnlyList<Shelf>)new[] { Shelf.ListsOfTracks("Top voted stations", ParseStationsJson(json)) };
        })))));

    public Task<Feed<Shelf>> LoadSearchFeed(string query) => Task.FromResult(new Feed<Shelf>(
        new[] { new Tab("all", query) },
        async _ => new FeedData<Shelf>(new PagedData<Shelf>.Single(async () =>
        {
            var tracks = await SearchStationsAsync(query);
            return (IReadOnlyList<Shelf>)new[] { Shelf.ListsOfTracks("Stations", tracks) };
        }))));

    public async Task<IReadOnlyList<QuickSearchItem>> LoadQuickSearch(string query)
    {
        var tracks = await SearchStationsAsync(query);
        return tracks.Take(10)
            .Select(t => new QuickSearchItem(t.Id, t.Title, t.Cover, t.Subtitle)).ToList();
    }

    public async Task<Track> LoadTrack(string id)
    {
        var uuid = id[(id.LastIndexOf(':') + 1)..];
        var json = await _http.GetStringAsync($"{ApiBase}/stations/byuuid/{Uri.EscapeDataString(uuid)}");
        var stations = ParseStationsJson(json);
        return stations.FirstOrDefault() ?? throw new EchoException($"Station not found: {id}");
    }

    public Task<LoadedStreamable> LoadStreamableMedia(Streamable streamable)
    {
        if (!streamable.Id.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            throw ClientException.NotSupported("Radio Browser extension only resolves station stream URLs");
        return Task.FromResult(new LoadedStreamable(
            StreamableMediaType.Server, new[] { new StreamableSource(streamable.Id) }));
    }

    public Task LaunchRadio(EchoMediaItem item) => Task.CompletedTask;

    public async Task<IReadOnlyList<Track>> LoadRadioTracks(Radio radio)
        => await SearchStationsAsync(radio.Title);
}
