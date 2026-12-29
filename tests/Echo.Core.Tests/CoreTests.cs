using Echo.Core.Extensions;
using Echo.Core.Models;
using Echo.Core.Services;
using Xunit;

namespace Echo.Core.Tests;

public class LyricsParserTests
{
    [Fact]
    public void Parse_SyncedLrc()
    {
        var lyrics = LyricsParser.Parse("[00:01.00]Hello\n[00:02.50]World\n[ti:Title]\nplain line");
        Assert.Equal(3, lyrics.Lines.Count);
        Assert.Equal(1000, lyrics.Lines[0].TimeMs);
        Assert.Equal("Hello", lyrics.Lines[0].Text);
        Assert.Equal(2500, lyrics.Lines[1].TimeMs);
        Assert.Null(lyrics.Lines[2].TimeMs);
    }

    [Fact]
    public void ActiveIndex_FindsCurrentLine()
    {
        var lyrics = LyricsParser.Parse("[00:01.00]A\n[00:05.00]B\n[00:10.00]C");
        Assert.Equal(-1, LyricsParser.ActiveIndex(lyrics, 500));
        Assert.Equal(0, LyricsParser.ActiveIndex(lyrics, 1000));
        Assert.Equal(1, LyricsParser.ActiveIndex(lyrics, 7000));
        Assert.Equal(2, LyricsParser.ActiveIndex(lyrics, 99_000));
    }
}

public class PlaybackQueueTests
{
    private static Track T(string id) => new() { Id = id, Title = id };

    [Fact]
    public void Next_Previous_Sequential()
    {
        var q = new PlaybackQueue();
        q.SetQueue(new[] { T("a"), T("b"), T("c") });
        Assert.Equal("a", q.Current!.Id);
        Assert.True(q.MoveNext());
        Assert.Equal("b", q.Current!.Id);
        Assert.True(q.MovePrevious());
        Assert.Equal("a", q.Current!.Id);
        Assert.False(q.MovePrevious()); // repeat off at start
    }

    [Fact]
    public void RepeatOne_StaysOnTrack()
    {
        var q = new PlaybackQueue { Repeat = RepeatMode.One };
        q.SetQueue(new[] { T("a"), T("b") });
        Assert.True(q.MoveNext());
        Assert.Equal(0, q.CurrentIndex);
    }

    [Fact]
    public void RepeatAll_WrapsAround()
    {
        var q = new PlaybackQueue { Repeat = RepeatMode.All };
        q.SetQueue(new[] { T("a"), T("b") });
        q.JumpTo(1);
        Assert.True(q.MoveNext());
        Assert.Equal(0, q.CurrentIndex);
    }

    [Fact]
    public void Shuffle_KeepsCurrentFirst_AndVisitsAll()
    {
        var q = new PlaybackQueue { Shuffle = true };
        q.SetQueue(Enumerable.Range(0, 8).Select(i => T("t" + i)).ToList());
        var seen = new HashSet<string> { q.Current!.Id };
        while (q.MoveNext()) seen.Add(q.Current!.Id);
        Assert.Equal(8, seen.Count);
    }

    [Fact]
    public void RemoveCurrent_MovesToNextAvailable()
    {
        var q = new PlaybackQueue();
        q.SetQueue(new[] { T("a"), T("b"), T("c") }, 1);
        q.RemoveAt(1);
        Assert.Equal("c", q.Current!.Id);
        q.RemoveAt(0);
        q.RemoveAt(0);
        Assert.Null(q.Current);
    }
}

public class SettingsTests
{
    [Fact]
    public void RoundTrip_PersistsAndroidKeys()
    {
        var dir = Path.Combine(Path.GetTempPath(), "echo-tests-" + Guid.NewGuid().ToString("N"));
        var file = Path.Combine(dir, "settings.json");
        var s1 = new SettingsService(file) { Theme = "dark", SkipSilence = true, CacheSize = 1024 };
        s1.Save();
        Assert.Contains("\"theme\": \"dark\"", File.ReadAllText(file));
        var s2 = new SettingsService(file);
        Assert.Equal("dark", s2.Theme);
        Assert.True(s2.SkipSilence);
        Assert.Equal(1024, s2.CacheSize);
    }

    [Fact]
    public void ExportImport()
    {
        var dir = Path.Combine(Path.GetTempPath(), "echo-tests-" + Guid.NewGuid().ToString("N"));
        var f1 = Path.Combine(dir, "a.json");
        var f2 = Path.Combine(dir, "b.json");
        var s1 = new SettingsService(f1) { Amoled = true };
        s1.Save();
        var s2 = new SettingsService(f2);
        s2.ImportJson(s1.ExportJson());
        Assert.True(s2.Amoled);
    }
}

public class OfflineFileNameTests
{
    [Fact]
    public void ParsesArtistDashTitle()
    {
        var (artist, title) = OfflineExtensionClient.ParseFileName("Queen - Bohemian Rhapsody");
        Assert.Equal("Queen", artist);
        Assert.Equal("Bohemian Rhapsody", title);
    }

    [Fact]
    public void NoDash_ReturnsNulls()
    {
        var (artist, title) = OfflineExtensionClient.ParseFileName("Just A Song");
        Assert.Null(artist);
        Assert.Null(title);
    }
}

public class ItunesPreviewExtensionTests
{
    private const string Fixture = """
    {"resultCount":1,"results":[{
      "trackId": 12345, "trackName": "Bohemian Rhapsody", "artistName": "Queen",
      "collectionName": "A Night At The Opera", "collectionId": 678,
      "artistId": 999, "artworkUrl100": "https://example.com/100x100bb.jpg",
      "previewUrl": "https://audio.example.com/preview.m4a",
      "trackTimeMillis": 354000, "primaryGenreName": "Rock",
      "releaseDate": "1975-10-31T00:00:00Z"}]}
    """;

    [Fact]
    public void Parse_MapsTrackFields()
    {
        var tracks = ItunesPreviewExtension.ParseSearchJson(Fixture);
        var track = Assert.Single(tracks);
        Assert.Equal("itunes:track:12345", track.Id);
        Assert.Equal("Bohemian Rhapsody", track.Title);
        Assert.Equal("Queen", track.Artists[0].Title);
        Assert.Equal("A Night At The Opera", track.Album!.Title);
        Assert.Equal(354000, track.DurationMs);
        Assert.Contains("600x600bb", track.Cover);
        Assert.Equal("itunes-preview", track.ExtensionId);
        Assert.Single(track.Streamables);
    }

    [Fact]
    public async Task Streamable_ResolvesPreviewUrl()
    {
        var ext = new ItunesPreviewExtension();
        var media = await ext.LoadStreamableMedia(
            new Streamable("https://audio.example.com/preview.m4a", 0, StreamableMediaType.Server));
        Assert.Equal("https://audio.example.com/preview.m4a", media.Sources[0].Url);
    }
}

public class QueueStateStoreTests
{
    [Fact]
    public void RoundTrip_PreservesQueueAndSettings()
    {
        var file = Path.Combine(Path.GetTempPath(), "echo-queue-" + Guid.NewGuid().ToString("N") + ".json");
        var store = new QueueStateStore(file);
        var queue = new PlaybackQueue { Shuffle = true, Repeat = RepeatMode.All };
        queue.SetQueue(new[]
        {
            new Track { Id = "a", Title = "A" },
            new Track { Id = "b", Title = "B" },
        }, 1);
        store.Save(queue);

        var loaded = store.Load();
        Assert.NotNull(loaded);
        Assert.Equal(2, loaded!.Tracks.Count);
        Assert.Equal("b", loaded.Tracks[1].Id);
        Assert.Equal(1, loaded.Index);
        Assert.True(loaded.Shuffle);
        Assert.Equal("All", loaded.Repeat);
    }
}

public class SettingsAutoSaveTests
{
    [Fact]
    public void PropertyChange_PersistsWithoutExplicitSave()
    {
        var dir = Path.Combine(Path.GetTempPath(), "echo-autosave-" + Guid.NewGuid().ToString("N"));
        var file = Path.Combine(dir, "settings.json");
        var s = new SettingsService(file);
        s.Amoled = true;
        s.CacheSize = 777;
        Assert.Contains("\"amoled\": true", File.ReadAllText(file));
        var reloaded = new SettingsService(file);
        Assert.True(reloaded.Amoled);
        Assert.Equal(777, reloaded.CacheSize);
    }
}

public class DeezerExtensionTests
{
    private const string SearchJson = """
        {"data":[
          {"id":3135556,"title":"Harder Better Faster Stronger","duration":224,
           "preview":"https://cdns-preview-1.dzcdn.net/stream/c1.mp3",
           "artist":{"id":27,"name":"Daft Punk"},
           "album":{"id":302127,"title":"Discovery","cover_medium":"https://x/cover.jpg","cover_big":"https://x/cover-big.jpg"},
           "type":"track"}
        ],"total":1}
        """;

    [Fact]
    public void ParseSearchJson_MapsPreviewArtistAlbumDuration()
    {
        var tracks = DeezerPreviewExtension.ParseSearchJson(SearchJson);
        var t = Assert.Single(tracks);
        Assert.Equal("deezer:track:3135556", t.Id);
        Assert.Equal("Harder Better Faster Stronger", t.Title);
        Assert.Equal(224_000, t.DurationMs);
        var streamable = Assert.Single(t.Streamables);
        Assert.Equal("https://cdns-preview-1.dzcdn.net/stream/c1.mp3", streamable.Id);
        Assert.Equal("Daft Punk", Assert.Single(t.Artists).Title);
        Assert.Equal("Discovery", t.Album!.Title);
        Assert.Equal("deezer-preview", t.ExtensionId);
    }

    [Fact]
    public void ParseSearchJson_NoData_ReturnsEmpty()
    {
        Assert.Empty(DeezerPreviewExtension.ParseSearchJson("""{"total":0}"""));
    }
}

public class RadioBrowserExtensionTests
{
    private const string StationsJson = """
        [{"stationuuid":"abc-123","name":"SomaFM Groove Salad",
          "url":"http://ice1.somafm.com/groovesalad-128-mp3",
          "url_resolved":"https://ice1.somafm.com/groovesalad-128-mp3",
          "homepage":"https://somafm.com","favicon":"https://x/favicon.png",
          "tags":"ambient chill","country":"United States","language":"English",
          "codec":"MP3","bitrate":128,"votes":100}]
        """;

    [Fact]
    public void ParseStationsJson_MapsStreamSubtitleAndLiveDuration()
    {
        var stations = RadioBrowserExtension.ParseStationsJson(StationsJson);
        var t = Assert.Single(stations);
        Assert.Equal("radio:station:abc-123", t.Id);
        Assert.Equal("SomaFM Groove Salad", t.Title);
        Assert.Null(t.DurationMs); // live radio
        var streamable = Assert.Single(t.Streamables);
        Assert.Equal("https://ice1.somafm.com/groovesalad-128-mp3", streamable.Id);
        Assert.Contains("United States", t.Subtitle);
        Assert.Contains("MP3 128 kbps", t.Subtitle);
        Assert.Equal("radio-browser", t.ExtensionId);
    }
}

public class YoutubeMusicExtensionTests
{
    private const string SearchJson = """
        {"contents":{"tabbedSearchResultsRenderer":{"tabs":[{"tabRenderer":{"content":{"sectionListRenderer":{"contents":[{"musicShelfRenderer":{"items":[{"musicResponsiveListItemRenderer":{"thumbnail":{"musicThumbnailRenderer":{"thumbnail":{"thumbnails":[{"url":"https://x/s.jpg","width":60,"height":60},{"url":"https://x/l.jpg","width":544,"height":544}]}}},"flexColumns":[{"musicResponsiveListItemFlexColumnRenderer":{"text":{"runs":[{"text":"Never Gonna Give You Up"}]}}},{"musicResponsiveListItemFlexColumnRenderer":{"text":{"runs":[{"text":"Song"},{"text":" \u2022 "},{"text":"Rick Astley","navigationEndpoint":{"browseEndpoint":{"browseId":"UCuAXrfaB0YJ59O8_lTgYlA"}}}]}}},{"musicResponsiveListItemFlexColumnRenderer":{"text":{"runs":[{"text":"Whenever You Need Somebody","navigationEndpoint":{"browseEndpoint":{"browseId":"MPREb123"}}}]}}},{"musicResponsiveListItemFlexColumnRenderer":{"text":{"runs":[{"text":"3:33"}]}}}],"navigationEndpoint":{"watchEndpoint":{"videoId":"dQw4w9WgXcQ"}}}}]}}]}}}}]}}}
        """;

    [Fact]
    public void ParseSearchJson_MapsVideoTitleArtistAlbumDuration()
    {
        var tracks = YoutubeMusicExtension.ParseSearchJson(SearchJson);
        var t = Assert.Single(tracks);
        Assert.Equal("ytmusic:dQw4w9WgXcQ", t.Id);
        Assert.Equal("Never Gonna Give You Up", t.Title);
        Assert.Equal("Rick Astley", Assert.Single(t.Artists).Title);
        Assert.Equal("Whenever You Need Somebody", t.Album!.Title);
        Assert.Equal(213_000, t.DurationMs);
        Assert.Equal("https://x/l.jpg", t.Cover);
        Assert.Equal("ytmusic", t.ExtensionId);
    }

    private const string PlayerJson = """
        {"streamingData":{"adaptiveFormats":[
          {"itag":140,"mimeType":"audio/mp4; codecs=\"mp4a.40.2\"","url":"https://x/a140.m4a"},
          {"itag":251,"mimeType":"audio/webm; codecs=\"opus\"","url":"https://x/a251.webm"},
          {"itag":18,"mimeType":"video/mp4","url":"https://x/v18.mp4"}
        ]},
        "videoDetails":{"videoId":"dQw4w9WgXcQ","title":"Never Gonna Give You Up","lengthSeconds":"213","author":"Rick Astley","thumbnail":{"thumbnails":[{"url":"https://x/t.jpg"}]}}}
        """;

    [Fact]
    public void ParsePlayerAudioUrl_PrefersItag251DirectUrl()
    {
        Assert.Equal("https://x/a251.webm", YoutubeMusicExtension.ParsePlayerAudioUrl(PlayerJson, "dQw4w9WgXcQ"));
    }

    [Fact]
    public void ParsePlayerAudioUrl_CipheredOnly_ThrowsWithExplanation()
    {
        const string ciphered = """
            {"streamingData":{"adaptiveFormats":[
              {"itag":251,"mimeType":"audio/webm; codecs=\"opus\"","signatureCipher":"s=ABC&sp=sig&url=https://x/ciphered"}
            ]}}
            """;
        var ex = Assert.Throws<Echo.Core.Clients.EchoException>(
            () => YoutubeMusicExtension.ParsePlayerAudioUrl(ciphered, "dQw4w9WgXcQ"));
        Assert.Contains("ciphered", ex.Message);
    }

    [Fact]
    public void ParsePlayerDetails_MapsTitleAuthorDuration()
    {
        var t = YoutubeMusicExtension.ParsePlayerDetails(PlayerJson, "dQw4w9WgXcQ");
        Assert.Equal("Never Gonna Give You Up", t.Title);
        Assert.Equal(213_000, t.DurationMs);
        Assert.Equal("Rick Astley", Assert.Single(t.Artists).Title);
    }
}

public class CombineExtensionTests
{
    private sealed class FakeMetadata : Echo.Core.Clients.IMusicExtensionClient
    {
        public static readonly Track MetaTrack = new()
        {
            Id = "deezer:track:42",
            Title = "Song Title (feat. Guest)",
            Artists = new List<Artist> { new() { Id = "deezer:artist:7", Title = "The Singer" } },
            Streamables = new List<Streamable> { new("https://preview.example/30s.mp3", 0, StreamableMediaType.Server) },
            Extras = new Dictionary<string, string> { ["extension_id"] = "deezer-preview" },
        };

        public ExtensionMetadata Metadata { get; } = new() { Id = "deezer-preview", Name = "FakeDeezer", Type = ExtensionType.Music, ClassName = "Fake.Metadata", Path = "builtin://fake-metadata", Version = "test-1" };
        public bool SupportsSearchFeed => true;
        public Task<Track> LoadTrack(string id) => Task.FromResult(MetaTrack);
    }

    private sealed class FakeAudio : Echo.Core.Clients.IMusicExtensionClient
    {
        public ExtensionMetadata Metadata { get; } = new() { Id = "ytmusic", Name = "FakeYT", Type = ExtensionType.Music, ClassName = "Fake.Audio", Path = "builtin://fake-audio", Version = "test-1" };
        public bool SupportsQuickSearch => true;
        public bool SupportsSearchFeed => true;

        public Task<IReadOnlyList<QuickSearchItem>> LoadQuickSearch(string query) =>
            Task.FromResult<IReadOnlyList<QuickSearchItem>>(
                new[] { new QuickSearchItem("ytmusic:vid1", "Song Title", null, "The Singer") });

        public Task<Track> LoadTrack(string id) => Task.FromResult(new Track
        {
            Id = id,
            Title = "Song Title",
            Streamables = new List<Streamable> { new(id, 0, StreamableMediaType.Server) },
            Extras = new Dictionary<string, string> { ["extension_id"] = "ytmusic" },
        });

        public Task<LoadedStreamable> LoadStreamableMedia(Streamable streamable) =>
            Task.FromResult(new LoadedStreamable(
                StreamableMediaType.Server,
                new[] { new StreamableSource("https://audio.example/full.mp3") }));
    }

    [Fact]
    public async Task LoadTrack_PreservesMetadataIdentityAndReplacesStream()
    {
        var combine = new CombineExtension(new FakeMetadata(),
            new Echo.Core.Clients.IMusicExtensionClient[] { new FakeAudio() });
        var track = await combine.LoadTrack("deezer:track:42");
        Assert.Equal("deezer:track:42", track.Id); // identity preserved
        Assert.Equal("combine", track.ExtensionId);
        Assert.Equal("https://preview.example/30s.mp3", track.Extras["combine_original_stream"]);
        Assert.Equal("deezer:track:42", Assert.Single(track.Streamables).Id); // metadata id, NOT preview url
    }

    [Fact]
    public async Task LoadStreamableMedia_MatchesViaAudioProviderIgnoringFeat()
    {
        var combine = new CombineExtension(new FakeMetadata(),
            new Echo.Core.Clients.IMusicExtensionClient[] { new FakeAudio() });
        var transformed = await combine.LoadTrack("deezer:track:42");
        var loaded = await combine.LoadStreamableMedia(transformed.Streamables[0]);
        Assert.Equal("https://audio.example/full.mp3", Assert.Single(loaded.Sources).Url);
    }

    [Fact]
    public void NormalizeTitle_StripsFeatAndDiacritics()
    {
        Assert.Equal("song title", CombineExtension.NormalizeTitle("Song Title (feat. Guest)"));
        Assert.Equal("beyonce song", CombineExtension.NormalizeTitle("Beyoncé Song [ft. Jay-Z]"));
    }
}

public class SpotifyExtensionTests
{
    [Fact]
    public void Pkce_Rfc7636TestVector()
    {
        // RFC 7636 Appendix B known vector.
        var challenge = SpotifyPkce.CreateCodeChallenge("dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk");
        Assert.Equal("E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM", challenge);
    }

    [Fact]
    public void Pkce_VerifierShape()
    {
        var v = SpotifyPkce.CreateCodeVerifier();
        Assert.Equal(64, v.Length);
        Assert.All(v, c => Assert.True(char.IsLetterOrDigit(c) || c is '-' or '_'));
    }

    [Fact]
    public void ParseTokenResponse_OkAndError()
    {
        var ok = SpotifyMetadataExtension.ParseTokenResponse(
            """{"access_token":"AT","refresh_token":"RT","expires_in":3600,"token_type":"Bearer"}""");
        Assert.Equal("AT", ok.AccessToken);
        Assert.Equal("RT", ok.RefreshToken);
        Assert.Equal(3600, ok.ExpiresInSeconds);

        var ex = Assert.Throws<Echo.Core.Clients.EchoException>(() =>
            SpotifyMetadataExtension.ParseTokenResponse(
                """{"error":"invalid_grant","error_description":"Refresh token revoked"}"""));
        Assert.Contains("invalid_grant", ex.Message);
    }

    [Fact]
    public void ParseTrack_MapsMetadataOnlyTrack()
    {
        const string json = """
            {"id":"4uLU6hMCjMI75M1A2tKUQC","name":"Never Gonna Give You Up","duration_ms":213000,"type":"track",
             "artists":[{"id":"0OdUWJ0bv35As5sX1aMM5u","name":"Rick Astley"}],
             "album":{"id":"57iQQH7muINP4WwLwZQp3e","name":"Whenever You Need Somebody","release_date":"1987-11-16",
                      "images":[{"url":"https://x/big.jpg"},{"url":"https://x/small.jpg"}]}}
            """;
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        var t = SpotifyMetadataExtension.ParseTrack(doc.RootElement);
        Assert.Equal("spotify:track:4uLU6hMCjMI75M1A2tKUQC", t.Id);
        Assert.Equal("Never Gonna Give You Up", t.Title);
        Assert.Equal(213_000, t.DurationMs);
        Assert.Equal("Rick Astley", Assert.Single(t.Artists).Title);
        Assert.Equal("Whenever You Need Somebody", t.Album!.Title);
        Assert.Equal("https://x/big.jpg", t.Cover);
        // Metadata-only: descriptor carries the Spotify id for Combine routing.
        Assert.Equal("spotify:track:4uLU6hMCjMI75M1A2tKUQC", Assert.Single(t.Streamables).Id);
        Assert.Equal("spotify", t.ExtensionId);
    }
}

public class SpotifyCookieTokenTests
{
    [Fact]
    public void ParseWebPlayerToken_Ok()
    {
        var t = SpotifyMetadataExtension.ParseWebPlayerTokenResponse(
            """{"accessToken":"EQC123","accessTokenExpirationTimestampMs":1893456000000,"isAnonymous":false,"clientId":"webplayer"}""");
        Assert.Equal("EQC123", t.AccessToken);
        Assert.Equal(1893456000000L, t.ExpiresAtMs);
    }

    [Fact]
    public void ParseWebPlayerToken_MissingAccessToken_Throws()
    {
        Assert.Throws<Echo.Core.Clients.EchoException>(() =>
            SpotifyMetadataExtension.ParseWebPlayerTokenResponse(
                """{"error":{"message":"no session"}}"""));
    }

    [Fact]
    public void ExtractSpDc_FromCookieHeader()
    {
        Assert.Equal("AQAB123xyz", SpotifyMetadataExtension.ExtractSpDcCookie(
            "sp_dc=AQAB123xyz; sp_key=abc; __Secure-TP=1"));
        Assert.Equal("AQAB123xyz", SpotifyMetadataExtension.ExtractSpDcCookie(
            "other=1; sp_dc=AQAB123xyz"));
    }

    [Fact]
    public void ExtractSpDc_RawValuePairAndMissing()
    {
        Assert.Equal("AQABraw", SpotifyMetadataExtension.ExtractSpDcCookie("AQABraw"));
        Assert.Equal("AQABpair", SpotifyMetadataExtension.ExtractSpDcCookie("sp_dc=AQABpair"));
        Assert.Null(SpotifyMetadataExtension.ExtractSpDcCookie("sp_key=only-other-cookie; x=1"));
        Assert.Null(SpotifyMetadataExtension.ExtractSpDcCookie("   "));
        Assert.Null(SpotifyMetadataExtension.ExtractSpDcCookie(null));
    }
}

public class SpotifyDeviceFlowTests
{
    [Fact]
    public void ParseDeviceAuthorization_Ok()
    {
        var a = SpotifyDeviceFlow.ParseDeviceAuthorization(
            """{"device_code":"DEV123","user_code":"AB12-CD","verification_uri_complete":"https://accounts.spotify.com/pair?flow_ctx=xyz:1700000000","expires_in":600,"interval":5}""");
        Assert.Equal("DEV123", a.DeviceCode);
        Assert.Equal("AB12-CD", a.UserCode);
        Assert.StartsWith("https://accounts.spotify.com/pair", a.VerificationUriComplete);
    }

    [Fact]
    public void ParseDeviceAuthorization_MissingOrError_Throws()
    {
        Assert.Throws<Echo.Core.Clients.EchoException>(() =>
            SpotifyDeviceFlow.ParseDeviceAuthorization("""{"device_code":"D"}"""));
        Assert.Throws<Echo.Core.Clients.EchoException>(() =>
            SpotifyDeviceFlow.ParseDeviceAuthorization("""{"error":"invalid_client"}"""));
    }

    [Fact]
    public void ExtractFlowContext_StripsTimestampAndQuery()
    {
        Assert.Equal("xyz", SpotifyDeviceFlow.ExtractFlowContext(
            "https://accounts.spotify.com/pair?flow_ctx=xyz:1700000000&foo=bar"));
        Assert.Equal("xyz", SpotifyDeviceFlow.ExtractFlowContext(
            "https://accounts.spotify.com/pair?flow_ctx=xyz"));
        Assert.Null(SpotifyDeviceFlow.ExtractFlowContext("https://accounts.spotify.com/pair"));
        Assert.Null(SpotifyDeviceFlow.ExtractFlowContext(null));
    }

    [Fact]
    public void ExtractFlowContext_FoundInHtmlFallback()
    {
        Assert.Equal("ctxXYZ", SpotifyDeviceFlow.ExtractFlowContext(
            "<a href=\"/pair?flow_ctx=ctxXYZ:1700000000&x=1\">approve</a>"));
    }

    [Fact]
    public void ExtractInitialToken_FromNextData()
    {
        var html = "<html><script id=\"__NEXT_DATA__\" type=\"application/json\">" +
                   "{\"props\":{\"initialToken\":\"CSRF123\",\"other\":1}}</script></html>";
        Assert.Equal("CSRF123", SpotifyDeviceFlow.ExtractInitialToken(html));
        Assert.Null(SpotifyDeviceFlow.ExtractInitialToken("<html>no data</html>"));
        Assert.Null(SpotifyDeviceFlow.ExtractInitialToken(null));
    }

    [Fact]
    public void ParsePairResolve_OkAndError()
    {
        Assert.True(SpotifyDeviceFlow.ParsePairResolve("""{"result":"ok"}"""));
        Assert.False(SpotifyDeviceFlow.ParsePairResolve("""{"result":"error"}"""));
        Assert.False(SpotifyDeviceFlow.ParsePairResolve("not json"));
        Assert.False(SpotifyDeviceFlow.ParsePairResolve(null));
    }
}

public class UnifiedRobustnessTests
{
    private sealed class BrokenExtension : Echo.Core.Clients.IMusicExtensionClient
    {
        public ExtensionMetadata Metadata { get; } = new() { Id = "broken", Name = "Broken", Type = ExtensionType.Music, ClassName = "Fake.Broken", Path = "builtin://broken", Version = "test-1" };
        public bool SupportsHomeFeed => true;
        public bool SupportsLibraryFeed => true;
        public Task<Feed<Shelf>> LoadHomeFeed() =>
            Task.FromException<Feed<Shelf>>(new System.Text.Json.JsonException("'<' is an invalid start of a value"));
        public Task<LoadedStreamable> LoadStreamableMedia(Streamable s) =>
            Task.FromException<LoadedStreamable>(new InvalidOperationException("provider exploded"));
    }

    private sealed class LibraryProviderExtension : Echo.Core.Clients.IMusicExtensionClient
    {
        public ExtensionMetadata Metadata { get; } = new() { Id = "fakeprov", Name = "FakeProv", Type = ExtensionType.Music, ClassName = "Fake.Lib", Path = "builtin://fakelib", Version = "test-1" };
        public bool SupportsLibraryFeed => true;
        public bool SupportsHomeFeed => true;

        public Task<Feed<Shelf>> LoadHomeFeed() => Task.FromResult(new Feed<Shelf>(
            new[] { new Tab("home", "Home") },
            _ => Task.FromResult(new FeedData<Shelf>(new Echo.Core.Helpers.PagedData<Shelf>.Single(async () =>
                (IReadOnlyList<Shelf>)new[] { Shelf.ListsOfTracks("Prov songs", new[] { ProvTrack }) })))));

        public Task<Feed<Shelf>> LoadLibraryFeed() => Task.FromResult(new Feed<Shelf>(
            new[] { new Tab("playlists", "Playlists") },
            _ => Task.FromResult(new FeedData<Shelf>(new Echo.Core.Helpers.PagedData<Shelf>.Single(async () =>
                (IReadOnlyList<Shelf>)new[] { Shelf.ListsOfTracks("Your playlists", new[] { ProvTrack }) })))));

        public Task<LoadedStreamable> LoadStreamableMedia(Streamable s) =>
            Task.FromResult(new LoadedStreamable(StreamableMediaType.Server,
                new[] { new StreamableSource("https://audio.example/ok.mp3") }));

        public static readonly Track ProvTrack = new()
        {
            Id = "fakeprov:track:1",
            Title = "Prov Song",
            Streamables = new List<Streamable> { new("fakeprov:track:1", 0, StreamableMediaType.Server) },
            Extras = new Dictionary<string, string> { ["extension_id"] = "fakeprov" },
        };
    }

    private static UnifiedExtensionClient MakeUnified()
    {
        var unified = new UnifiedExtensionClient();
        unified.SetMusicExtensions(new Echo.Core.Clients.IMusicExtensionClient[]
            { new BrokenExtension(), new LibraryProviderExtension() });
        return unified;
    }

    [Fact]
    public async Task HomeFeed_ProviderJsonFailure_DegradesToErrorShelf()
    {
        using var unified = MakeUnified();
        var feed = await unified.LoadHomeFeed();
        var data = await feed.GetPagedData(feed.Tabs.FirstOrDefault());
        var shelves = await data.PagedData.LoadAll();
        Assert.Contains(shelves, s => s.Kind == ShelfKind.Error && (s.Message ?? "").Contains("Broken"));
        Assert.Contains(shelves, s => s.Title == "Prov songs");
    }

    [Fact]
    public async Task LibraryFeed_IncludesProviderTabsWithPrefix()
    {
        using var unified = MakeUnified();
        var feed = await unified.LoadLibraryFeed();
        var tab = Assert.Single(feed.Tabs, t => t.Id == "fakeprov:playlists");
        Assert.Equal("FakeProv: Playlists", tab.Title);
        var data = await feed.GetPagedData(tab);
        var shelves = await data.PagedData.LoadAll();
        Assert.Contains(shelves, s => s.Tracks is { Count: 1 });
    }

    [Fact]
    public async Task LoadStreamableMedia_NonEchoFailure_FallsThroughToNextProvider()
    {
        using var unified = MakeUnified();
        var loaded = await unified.LoadStreamableMedia(
            new Streamable("fakeprov:track:1", 0, StreamableMediaType.Server));
        Assert.Equal("https://audio.example/ok.mp3", Assert.Single(loaded.Sources).Url);
    }
}

public class UnifiedPlaylistDelegationTests
{
    private sealed class PlaylistProvider : Echo.Core.Clients.IMusicExtensionClient
    {
        public ExtensionMetadata Metadata { get; } = new() { Id = "fakeprov", Name = "FakeProv", Type = ExtensionType.Music, ClassName = "Fake.Lib", Path = "builtin://fakelib", Version = "test-1" };
        public static readonly Track ProvTrack = new()
        {
            Id = "fakeprov:track:1",
            Title = "Prov Song",
            Streamables = new List<Streamable> { new("fakeprov:track:1", 0, StreamableMediaType.Server) },
            Extras = new Dictionary<string, string> { ["extension_id"] = "fakeprov" },
        };
        public Task<Feed<Track>> LoadPlaylistTracks(string id) => Task.FromResult(new Feed<Track>(
            new[] { new Tab("tracks", "Tracks") },
            _ => Task.FromResult(new FeedData<Track>(new Echo.Core.Helpers.PagedData<Track>.Single(async () =>
                (IReadOnlyList<Track>)new[] { ProvTrack }))))));
    }

    [Fact]
    public async Task LoadPlaylistTracks_ProviderId_DelegatesToProvider()
    {
        using var unified = new UnifiedExtensionClient();
        unified.SetMusicExtensions(new Echo.Core.Clients.IMusicExtensionClient[] { new PlaylistProvider() });
        var feed = await unified.LoadPlaylistTracks("fakeprov:playlist:9");
        var data = await feed.GetPagedData(feed.Tabs.FirstOrDefault());
        var tracks = await data.PagedData.LoadAll();
        Assert.Single(tracks);
        Assert.Equal("Prov Song", tracks[0].Title);
    }
}
