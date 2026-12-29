using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Echo.Core.Clients;
using Echo.Core.Helpers;
using Echo.Core.Models;

namespace Echo.Core.Extensions;

/// <summary>
/// PKCE helpers for Spotify OAuth (Authorization Code with PKCE is the
/// public-client flow: no client secret, so a desktop app can offer it
/// safely). Pure functions — unit-testable (RFC 7636 test vector).
/// </summary>
public static class SpotifyPkce
{
    public static string CreateCodeVerifier()
    {
        var bytes = new byte[48];
        RandomNumberGenerator.Fill(bytes);
        return Base64Url(bytes);
    }

    public static string CreateCodeChallenge(string verifier)
    {
        var hash = SHA256.HashData(Encoding.ASCII.GetBytes(verifier));
        return Base64Url(hash);
    }

    public static string CreateState() => Guid.NewGuid().ToString("N");

    public static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

/// <summary>Parsed Spotify OAuth token endpoint response.</summary>
public sealed record SpotifyTokenResponse(string AccessToken, string? RefreshToken, int ExpiresInSeconds);

/// <summary>Parsed open.spotify.com web-player token response
/// (accessToken + absolute expiry in unix ms).</summary>
public sealed record SpotifyWebTokenResponse(string AccessToken, long ExpiresAtMs);

/// <summary>
/// Windows-native Spotify METADATA extension (F03/F04/F14/F31): the user's
/// own playlists, liked songs, search, albums and artists via the Spotify
/// Web API. It never resolves audio (Spotify has no credential-free audio
/// API and removed track previews in 2024) — playback goes through
/// <see cref="CombineExtension"/> with YouTube Music/Deezer audio.
/// Authentication is OAuth 2.0 + PKCE with the USER's own registered
/// Spotify app (client id entered in the app; no secret involved):
/// browser login + loopback redirect handled by
/// Echo.Windows.Services.SpotifyAuthService, which supplies access tokens
/// here through <paramref name="tokenProvider"/>.
/// This is NOT the Android Spotify extension (DEX bytecode cannot run on
/// Windows); it is a native rewrite against the same client contract.
/// </summary>
public sealed class SpotifyMetadataExtension : IMusicExtensionClient
{
    public const string ExtensionId = "spotify";
    public const string ApiBase = "https://api.spotify.com/v1";

    private readonly Func<Task<string?>> _tokenProvider;
    private readonly Action? _onLogout;
    private readonly HttpClient _http;

    public SpotifyMetadataExtension(
        Func<Task<string?>> tokenProvider,
        HttpClient? http = null,
        Action? onLogout = null)
    {
        _tokenProvider = tokenProvider;
        _onLogout = onLogout;
        _http = http ?? new HttpClient();
        Metadata = new ExtensionMetadata
        {
            ClassName = "Echo.Core.Extensions.SpotifyMetadataExtension",
            Path = "builtin://spotify",
            Type = ExtensionType.Music,
            Id = ExtensionId,
            Name = "Spotify (metadata)",
            Version = "windows-1.0",
            Description = "Your Spotify playlists and library as metadata. Audio comes from Combine (YouTube Music / Deezer). Connect your account on this page first.",
            Author = "Echo for Windows (builtin)",
            AuthorUrl = "https://developer.spotify.com/",
            IsEnabled = true,
        };
    }

    public ExtensionMetadata Metadata { get; }
    public bool SupportsHomeFeed => true;
    public bool SupportsLibraryFeed => true;
    public bool SupportsSearchFeed => true;
    public bool SupportsQuickSearch => true;
    public bool SupportsLogin => true;
    public bool SupportsRadio => true;

    // ---------- OAuth token response parsing (shared with the Windows auth service) ----------

    /// <summary>
    /// Parses the open.spotify.com token payload
    /// {"accessToken":"...","accessTokenExpirationTimestampMs":169...}
    /// returned when exchanging the sp_dc session cookie.
    /// </summary>
    public static SpotifyWebTokenResponse ParseWebPlayerTokenResponse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (!root.TryGetProperty("accessToken", out var at)
            || at.ValueKind != JsonValueKind.String
            || string.IsNullOrWhiteSpace(at.GetString()))
            throw new EchoException("Spotify web token response missing accessToken");
        long expiresAtMs;
        if (root.TryGetProperty("accessTokenExpirationTimestampMs", out var ex)
            && ex.TryGetInt64(out var ms) && ms > 0)
            expiresAtMs = ms;
        else if (root.TryGetProperty("expires_in", out var ei) && ei.TryGetInt32(out var secs) && secs > 0)
            expiresAtMs = DateTimeOffset.UtcNow.AddSeconds(secs).ToUnixTimeMilliseconds();
        else
            expiresAtMs = DateTimeOffset.UtcNow.AddHours(1).ToUnixTimeMilliseconds();
        return new SpotifyWebTokenResponse(at.GetString()!, expiresAtMs);
    }

    /// <summary>
    /// Extracts the sp_dc session-cookie VALUE from user input: accepts a
    /// full Cookie header ("sp_dc=...; other=..."), a lone "sp_dc=..."
    /// pair, or the raw cookie value. Returns null when no sp_dc present.
    /// The password is never involved — sp_dc is the session token Spotify
    /// sets after the user logs in on accounts.spotify.com itself.
    /// </summary>
    public static string? ExtractSpDcCookie(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return null;
        var s = input.Trim();
        foreach (var part in s.Split(';'))
        {
            var kv = part.Split('=', 2);
            if (kv.Length == 2 && kv[0].Trim() == "sp_dc")
            {
                var v = Uri.UnescapeDataString(kv[1].Trim());
                return v.Length > 0 ? v : null;
            }
        }
        // No pair matched: a lone raw value (no separators) is accepted,
        // anything else (a header without sp_dc) is not.
        if (!s.Contains('=') && !s.Contains(';') && !s.Contains(' ') && !s.Contains('\n'))
            return Uri.UnescapeDataString(s);
        return null;
    }

    public static SpotifyTokenResponse ParseTokenResponse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        string S(string n) => root.TryGetProperty(n, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() ?? "" : "";
        if (root.TryGetProperty("error", out _))
            throw new EchoException($"Spotify token error: {S("error")} - {S("error_description")}");
        var access = S("access_token");
        if (access.Length == 0) throw new EchoException("Spotify token response missing access_token");
        var expires = root.TryGetProperty("expires_in", out var e) && e.TryGetInt32(out var v) ? v : 3600;
        var refresh = S("refresh_token");
        return new SpotifyTokenResponse(access, refresh.Length > 0 ? refresh : null, expires);
    }

    // ---------- HTTP ----------

    private async Task<string> GetJsonAsync(string url)
    {
        var token = await _tokenProvider()
            ?? throw ClientException.LoginRequired("Spotify (connect your account on the Extensions page)");
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        using var resp = await _http.SendAsync(req);
        if (resp.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            throw ClientException.LoginRequired("Spotify (session expired — reconnect on the Extensions page)");
        var body = await resp.Content.ReadAsStringAsync();
        if (!resp.IsSuccessStatusCode)
            throw new EchoException($"Spotify API error {(int)resp.StatusCode} for {url}");
        if (!body.TrimStart().StartsWith('{'))
            throw new EchoException(
                $"Spotify returned a non-JSON response (HTTP {(int)resp.StatusCode}) — the session may be blocked or expired; reconnect on the Extensions page");
        return body;
    }

    /// <summary>Collects "items" across Spotify paging links (max 10 pages / 1000 items).</summary>
    private async Task<List<JsonElement>> GetAllItemsAsync(string firstUrl)
    {
        var all = new List<JsonElement>();
        var url = firstUrl;
        for (int page = 0; page < 10 && url is not null; page++)
        {
            using var doc = JsonDocument.Parse(await GetJsonAsync(url));
            if (!doc.RootElement.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
                break;
            foreach (var item in items.EnumerateArray())
                all.Add(item.Clone());
            url = doc.RootElement.TryGetProperty("next", out var next) && next.ValueKind == JsonValueKind.String
                ? next.GetString() : null;
            if (all.Count >= 1000) break;
        }
        return all;
    }

    // ---------- Parsing (unit-testable) ----------

    private static string S(JsonElement e, string n) =>
        e.TryGetProperty(n, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() ?? "" : "";
    private static long L(JsonElement e, string n) =>
        e.TryGetProperty(n, out var p) && p.TryGetInt64(out var v) ? v : 0;

    private static string? FirstImage(JsonElement e, string prop = "images")
    {
        if (e.TryGetProperty(prop, out var imgs) && imgs.ValueKind == JsonValueKind.Array)
            foreach (var img in imgs.EnumerateArray())
                if (S(img, "url") is { Length: > 0 } u) return u;
        return null;
    }

    /// <summary>Maps a Spotify track object to a metadata-only <see cref="Track"/>.</summary>
    public static Track ParseTrack(JsonElement t)
    {
        var id = S(t, "id");
        var artists = new List<Artist>();
        if (t.TryGetProperty("artists", out var arr) && arr.ValueKind == JsonValueKind.Array)
            foreach (var a in arr.EnumerateArray())
                artists.Add(new Artist { Id = "spotify:artist:" + S(a, "id"), Title = S(a, "name") });

        Album? album = null;
        if (t.TryGetProperty("album", out var al) && al.ValueKind == JsonValueKind.Object && S(al, "id").Length > 0)
        {
            album = new Album
            {
                Id = "spotify:album:" + S(al, "id"),
                Title = S(al, "name"),
                Cover = FirstImage(al),
                Background = FirstImage(al),
                ReleaseDate = S(al, "release_date"),
            };
        }

        var trackId = "spotify:track:" + id;
        return new Track
        {
            Id = trackId,
            Title = S(t, "name"),
            Cover = album?.Cover,
            Background = album?.Cover,
            DurationMs = L(t, "duration_ms") > 0 ? L(t, "duration_ms") : null,
            Artists = artists,
            Album = album,
            // Metadata-only: the descriptor carries the Spotify track id;
            // Combine resolves actual audio via an audio provider.
            Streamables = new List<Streamable>
            {
                new(trackId, 0, StreamableMediaType.Server, "via Combine audio provider"),
            },
            Subtitle = string.Join(", ", artists.Select(a => a.Title)),
            Extras = new Dictionary<string, string> { ["extension_id"] = ExtensionId },
        };
    }

    private static Playlist ParsePlaylist(JsonElement p) => new()
    {
        Id = "spotify:playlist:" + S(p, "id"),
        Title = S(p, "name"),
        Description = S(p, "description"),
        Cover = FirstImage(p),
        Background = FirstImage(p),
        Extras = new Dictionary<string, string> { ["extension_id"] = ExtensionId },
    };

    private static string NumericId(string id) => id[(id.LastIndexOf(':') + 1)..];

    // ---------- Feeds ----------

    public Task<Feed<Shelf>> LoadHomeFeed() => Task.FromResult(new Feed<Shelf>(
        new[] { new Tab("home", "Home") },
        _ => Task.FromResult(new FeedData<Shelf>(new PagedData<Shelf>.Single(async () =>
        {
            if (await _tokenProvider() is null)
                return (IReadOnlyList<Shelf>)new[]
                {
                    Shelf.Error("Spotify not connected — open Extensions → Spotify and connect your account"),
                };
            var shelves = new List<Shelf>();
            var playlists = await GetAllItemsAsync($"{ApiBase}/me/playlists?limit=50");
            if (playlists.Count > 0)
                shelves.Add(Shelf.Media("Your playlists",
                    playlists.Select(p => (EchoMediaItem)ParsePlaylist(p)).ToList()));
            var liked = await GetAllItemsAsync($"{ApiBase}/me/tracks?limit=50");
            var likedTracks = liked
                .Where(i => i.TryGetProperty("track", out var tr) && tr.ValueKind == JsonValueKind.Object)
                .Select(i => ParseTrack(i.GetProperty("track")))
                .ToList();
            if (likedTracks.Count > 0)
                shelves.Add(Shelf.ListsOfTracks("Liked songs", likedTracks));
            return (IReadOnlyList<Shelf>)shelves;
        })))));

    public Task<Feed<Shelf>> LoadLibraryFeed() => Task.FromResult(new Feed<Shelf>(
        new[] { new Tab("playlists", "Playlists"), new Tab("liked", "Liked songs") },
        async tab => new FeedData<Shelf>(new PagedData<Shelf>.Single(async () =>
        {
            if (tab?.Id == "playlists")
            {
                var playlists = await GetAllItemsAsync($"{ApiBase}/me/playlists?limit=50");
                return (IReadOnlyList<Shelf>)new[]
                {
                    Shelf.Media("Playlists", playlists.Select(p => (EchoMediaItem)ParsePlaylist(p)).ToList()),
                };
            }
            var liked = await GetAllItemsAsync($"{ApiBase}/me/tracks?limit=50");
            var tracks = liked
                .Where(i => i.TryGetProperty("track", out var tr) && tr.ValueKind == JsonValueKind.Object)
                .Select(i => ParseTrack(i.GetProperty("track")))
                .ToList();
            return (IReadOnlyList<Shelf>)new[] { Shelf.ListsOfTracks("Liked songs", tracks) };
        }))));

    public async Task<IReadOnlyList<Track>> SearchTracksAsync(string query)
    {
        var url = $"{ApiBase}/search?q={Uri.EscapeDataString(query)}&type=track&limit=50";
        using var doc = JsonDocument.Parse(await GetJsonAsync(url));
        var results = new List<Track>();
        if (doc.RootElement.TryGetProperty("tracks", out var tracks)
            && tracks.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in items.EnumerateArray())
                if (item.ValueKind == JsonValueKind.Object && S(item, "id").Length > 0)
                    results.Add(ParseTrack(item));
        }
        return results;
    }

    public Task<Feed<Shelf>> LoadSearchFeed(string query) => Task.FromResult(new Feed<Shelf>(
        new[] { new Tab("all", query) },
        async _ => new FeedData<Shelf>(new PagedData<Shelf>.Single(async () =>
            (IReadOnlyList<Shelf>)new[] { Shelf.ListsOfTracks("Songs", await SearchTracksAsync(query)) }))));

    public async Task<IReadOnlyList<QuickSearchItem>> LoadQuickSearch(string query)
    {
        var tracks = await SearchTracksAsync(query);
        return tracks.Take(10)
            .Select(t => new QuickSearchItem(t.Id, t.Title, t.Cover, t.Subtitle)).ToList();
    }

    // ---------- Items ----------

    public async Task<Track> LoadTrack(string id)
    {
        using var doc = JsonDocument.Parse(await GetJsonAsync($"{ApiBase}/tracks/{NumericId(id)}"));
        return ParseTrack(doc.RootElement);
    }

    public async Task<Album> LoadAlbum(string id)
    {
        using var doc = JsonDocument.Parse(await GetJsonAsync($"{ApiBase}/albums/{NumericId(id)}"));
        var root = doc.RootElement;
        var artists = new List<Artist>();
        if (root.TryGetProperty("artists", out var arr) && arr.ValueKind == JsonValueKind.Array)
            foreach (var a in arr.EnumerateArray())
                artists.Add(new Artist { Id = "spotify:artist:" + S(a, "id"), Title = S(a, "name") });
        return new Album
        {
            Id = "spotify:album:" + NumericId(id),
            Title = S(root, "name"),
            Cover = FirstImage(root),
            Background = FirstImage(root),
            ReleaseDate = S(root, "release_date"),
            TrackCount = L(root, "total_tracks") > 0 ? L(root, "total_tracks") : null,
            Artists = artists,
            Extras = new Dictionary<string, string> { ["extension_id"] = ExtensionId },
        };
    }

    public Task<Feed<Track>> LoadAlbumTracks(string id) => Task.FromResult(new Feed<Track>(
        new[] { new Tab("tracks", "Tracks") },
        _ => Task.FromResult(new FeedData<Track>(new PagedData<Track>.Single(async () =>
        {
            var items = await GetAllItemsAsync($"{ApiBase}/albums/{NumericId(id)}/tracks?limit=100");
            return (IReadOnlyList<Track>)items
                .Where(i => S(i, "id").Length > 0)
                .Select(ParseTrack).ToList();
        })))));
    public async Task<Artist> LoadArtist(string id)
    {
        using var doc = JsonDocument.Parse(await GetJsonAsync($"{ApiBase}/artists/{NumericId(id)}"));
        var root = doc.RootElement;
        return new Artist
        {
            Id = "spotify:artist:" + NumericId(id),
            Title = S(root, "name"),
            Cover = FirstImage(root),
            BackgroundCover = FirstImage(root),
            Extras = new Dictionary<string, string> { ["extension_id"] = ExtensionId },
        };
    }

    public Task<Feed<Shelf>> LoadArtistFeed(string id) => Task.FromResult(new Feed<Shelf>(
        new[] { new Tab("tracks", "Tracks") },
        _ => Task.FromResult(new FeedData<Shelf>(new PagedData<Shelf>.Single(async () =>
        {
            using var doc = JsonDocument.Parse(
                await GetJsonAsync($"{ApiBase}/artists/{NumericId(id)}/top-tracks?market=IT"));
            var tracks = new List<Track>();
            if (doc.RootElement.TryGetProperty("tracks", out var arr) && arr.ValueKind == JsonValueKind.Array)
                foreach (var item in arr.EnumerateArray())
                    if (S(item, "id").Length > 0) tracks.Add(ParseTrack(item));
            return (IReadOnlyList<Shelf>)new[] { Shelf.ListsOfTracks("Top tracks", tracks) };
        })))));

    public async Task<Playlist> LoadPlaylist(string id)
    {
        using var doc = JsonDocument.Parse(await GetJsonAsync($"{ApiBase}/playlists/{NumericId(id)}"));
        return ParsePlaylist(doc.RootElement);
    }

    public Task<Feed<Track>> LoadPlaylistTracks(string id) => Task.FromResult(new Feed<Track>(
        new[] { new Tab("tracks", "Tracks") },
        _ => Task.FromResult(new FeedData<Track>(new PagedData<Track>.Single(async () =>
        {
            var items = await GetAllItemsAsync($"{ApiBase}/playlists/{NumericId(id)}/tracks?limit=100");
            var tracks = new List<Track>();
            foreach (var item in items)
            {
                if (!item.TryGetProperty("track", out var tr) || tr.ValueKind != JsonValueKind.Object) continue;
                if (S(tr, "id").Length == 0) continue;
                if (S(tr, "type") is { Length: > 0 } type && type != "track") continue; // skip episodes
                tracks.Add(ParseTrack(tr));
            }
            return (IReadOnlyList<Track>)tracks;
        })))));

    /// <summary>
    /// Spotify is metadata-only here ON PURPOSE: it exposes no audio
    /// streams to apps. Resolution is delegated to Combine instances
    /// (Spotify metadata + YouTube Music/Deezer audio) by the playback
    /// pipeline's fall-through, so this throws NotSupported directly.
    /// </summary>
    public Task<LoadedStreamable> LoadStreamableMedia(Streamable streamable) =>
        throw ClientException.NotSupported(
            "Spotify metadata provider does not serve audio — play via Combine (Spotify + YouTube Music)");

    public Task LaunchRadio(EchoMediaItem item) => Task.CompletedTask;

    public async Task<IReadOnlyList<Track>> LoadRadioTracks(Radio radio)
        => await SearchTracksAsync(radio.Title);

    // ---------- Login state (real OAuth is handled by the Windows auth service) ----------

    public async Task<bool> IsLoggedIn() => await _tokenProvider() is not null;

    public async Task<IReadOnlyList<ExtensionUser>> GetUsers()
    {
        if (await _tokenProvider() is null) return Array.Empty<ExtensionUser>();
        using var doc = JsonDocument.Parse(await GetJsonAsync($"{ApiBase}/me"));
        var root = doc.RootElement;
        var name = S(root, "display_name");
        return new[] { new ExtensionUser(S(root, "id"), name.Length > 0 ? name : S(root, "id"), FirstImage(root)) };
    }

    public Task LoginWithForm(IReadOnlyDictionary<string, string> values) =>
        throw ClientException.NotSupported("Spotify uses browser OAuth (Extensions page → Connect), not a login form");

    public Task Logout()
    {
        _onLogout?.Invoke();
        return Task.CompletedTask;
    }
}
