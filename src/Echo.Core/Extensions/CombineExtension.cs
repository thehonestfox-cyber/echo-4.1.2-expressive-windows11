using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Echo.Core.Clients;
using Echo.Core.Helpers;
using Echo.Core.Models;

namespace Echo.Core.Extensions;

/// <summary>
/// Native Windows port of the Android "Combine" extension
/// (dutixlf/echo-combine-extension): one provider supplies metadata
/// (search, home, albums, artists, library actions) and separate
/// providers supply the actual audio streams. The metadata provider's
/// own stream descriptors are discarded and never resolved; instead the
/// track is matched (normalized title/artist) against the audio
/// providers and their stream is used. The metadata track's identity
/// (Id, title, artwork) is preserved.
///
/// The Android original is configurable in its settings UI; this Windows
/// implementation is wired with a fixed pairing (metadata = Deezer
/// previews catalog, audio = YouTube Music) registered in App.xaml.cs —
/// additional pairings only differ by constructor arguments.
/// </summary>
public sealed class CombineExtension : IMusicExtensionClient
{
    public const string CombineId = "combine";
    private const string OriginalStreamKey = "combine_original_stream";
    private const string MatchTrackKey = "combine_match_track";
    private const string MetadataExtKey = "combine_metadata_ext";

    private static readonly Regex FeatureBrackets = new(
        @"[\[(]\s*(?:feat\.?|ft\.?|featuring|with)\s+[^\]\)]*[\])]",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex FeatureSuffix = new(
        @"\s+(?:feat\.?|ft\.?|featuring|with)\s+.*$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex NonAlnum = new(@"[^a-z0-9]+", RegexOptions.Compiled);

    private readonly IMusicExtensionClient _metadata;
    private readonly IReadOnlyList<IMusicExtensionClient> _audioProviders;
    private readonly bool _firstAvailable;

    public CombineExtension(
        IMusicExtensionClient metadata,
        IReadOnlyList<IMusicExtensionClient> audioProviders,
        bool firstAvailable = true,
        string combineId = CombineId)
    {
        _metadata = metadata;
        _audioProviders = audioProviders;
        _firstAvailable = firstAvailable;
        Metadata = new ExtensionMetadata
        {
            ClassName = "Echo.Core.Extensions.CombineExtension",
            Path = "builtin://" + combineId,
            Type = ExtensionType.Music,
            Id = combineId,
            Name = $"Combine ({metadata.Metadata.Name} + {string.Join(", ", audioProviders.Select(a => a.Metadata.Name))})",
            Version = "windows-1.0",
            Description = $"Uses {metadata.Metadata.Name} for metadata and {string.Join(", ", audioProviders.Select(a => a.Metadata.Name))} for audio streams. The metadata provider's own streams are never used.",
            Author = "Echo for Windows (builtin; port of dutixlf/echo-combine-extension)",
            IsEnabled = true,
        };
    }

    public ExtensionMetadata Metadata { get; }
    public bool SupportsHomeFeed => _metadata.SupportsHomeFeed;
    public bool SupportsLibraryFeed => _metadata.SupportsLibraryFeed;
    public bool SupportsSearchFeed => true;
    public bool SupportsQuickSearch => true;
    public bool SupportsRadio => true;
    public bool SupportsLyrics => _metadata.SupportsLyrics;
    public bool SupportsLike => _metadata.SupportsLike;
    public bool SupportsSave => _metadata.SupportsSave;
    public bool SupportsFollow => _metadata.SupportsFollow;
    public bool SupportsHide => _metadata.SupportsHide;
    public bool SupportsShare => _metadata.SupportsShare;
    public bool SupportsPlaylistEdit => _metadata.SupportsPlaylistEdit;

    // ---------- Transform helpers ----------

    /// <summary>
    /// Replaces a metadata track's streamables with a Combine marker whose
    /// Id is the metadata track Id (identity preserved); playback resolves
    /// it through the audio providers. The original descriptor is kept in
    /// extras for reference (combine_original_stream), like the Android port.
    /// </summary>
    public Track Transform(Track track) => track with
    {
        Streamables = new List<Streamable>
        {
            new(track.Id, 0, StreamableMediaType.Server, "via Combine audio provider"),
        },
        Extras = new Dictionary<string, string>(track.Extras)
        {
            ["extension_id"] = Metadata.Id,
            [OriginalStreamKey] = track.Streamables.FirstOrDefault()?.Id ?? "",
            [MatchTrackKey] = "1",
            [MetadataExtKey] = _metadata.Metadata.Id,
        },
    };

    private Shelf TransformShelf(Shelf shelf) => shelf.Tracks is { } tracks
        ? shelf with { Tracks = tracks.Select(Transform).ToList() }
        : shelf.Items is { } items
            ? shelf with { Items = items.Select(i => i is Track t ? Transform(t) : i).ToList() }
            : shelf;

    private async Task<Feed<Shelf>> TransformFeedAsync(Task<Feed<Shelf>> feedTask)
    {
        var feed = await feedTask;
        return new Feed<Shelf>(feed.Tabs, async tab =>
        {
            var data = await feed.GetPagedData(tab);
            var paged = new PagedData<Shelf>.Continuous(async continuation =>
            {
                var page = await data.PagedData.LoadPage(continuation);
                return new Page<Shelf>(page.Data.Select(TransformShelf).ToList(), page.Continuation);
            });
            return data with { PagedData = paged };
        });
    }

    private async Task<Feed<Track>> TransformTrackFeedAsync(Task<Feed<Track>> feedTask)
    {
        var feed = await feedTask;
        return new Feed<Track>(feed.Tabs, async tab =>
        {
            var data = await feed.GetPagedData(tab);
            var paged = new PagedData<Track>.Continuous(async continuation =>
            {
                var page = await data.PagedData.LoadPage(continuation);
                return new Page<Track>(page.Data.Select(Transform).ToList(), page.Continuation);
            });
            return data with { PagedData = paged };
        });
    }

    // ---------- Metadata delegation (feeds/search/details/library) ----------

    public Task<Feed<Shelf>> LoadHomeFeed() => TransformFeedAsync(_metadata.LoadHomeFeed());
    public Task<Feed<Shelf>> LoadLibraryFeed() => TransformFeedAsync(_metadata.LoadLibraryFeed());
    public Task<Feed<Shelf>> LoadSearchFeed(string query) => TransformFeedAsync(_metadata.LoadSearchFeed(query));
    public Task<IReadOnlyList<QuickSearchItem>> LoadQuickSearch(string query) => _metadata.LoadQuickSearch(query);

    public async Task<Track> LoadTrack(string id) => Transform(await _metadata.LoadTrack(id));
    public Task<Album> LoadAlbum(string id) => _metadata.LoadAlbum(id);
    public Task<Feed<Track>> LoadAlbumTracks(string id) => TransformTrackFeedAsync(_metadata.LoadAlbumTracks(id));
    public Task<Artist> LoadArtist(string id) => _metadata.LoadArtist(id);
    public Task<Feed<Shelf>> LoadArtistFeed(string id) => TransformFeedAsync(_metadata.LoadArtistFeed(id));
    public Task<Playlist> LoadPlaylist(string id) => _metadata.LoadPlaylist(id);
    public Task<Feed<Track>> LoadPlaylistTracks(string id) => TransformTrackFeedAsync(_metadata.LoadPlaylistTracks(id));

    public Task LaunchRadio(EchoMediaItem item) => _metadata.LaunchRadio(item);

    public async Task<IReadOnlyList<Track>> LoadRadioTracks(Radio radio) =>
        (await _metadata.LoadRadioTracks(radio)).Select(Transform).ToList();

    public Task<Lyrics> LoadLyrics(Track track) => _metadata.LoadLyrics(track);
    public Task<IReadOnlyList<Lyrics>> SearchLyrics(Track track) => _metadata.SearchLyrics(track);
    public Task<IReadOnlyList<Chapter>> LoadChapters(Track track) => _metadata.LoadChapters(track);

    // Library actions come from the metadata provider (Android Combine parity).
    public Task LikeItem(EchoMediaItem item, bool like) => _metadata.LikeItem(item, like);
    public Task<bool> IsItemLiked(EchoMediaItem item) => _metadata.IsItemLiked(item);
    public Task SaveToLibrary(EchoMediaItem item, bool save) => _metadata.SaveToLibrary(item, save);
    public Task<bool> IsItemSaved(EchoMediaItem item) => _metadata.IsItemSaved(item);
    public Task FollowItem(EchoMediaItem item, bool follow) => _metadata.FollowItem(item, follow);
    public Task<bool> IsFollowing(EchoMediaItem item) => _metadata.IsFollowing(item);
    public Task HideItem(EchoMediaItem item, bool hide) => _metadata.HideItem(item, hide);
    public Task<bool> IsItemHidden(EchoMediaItem item) => _metadata.IsItemHidden(item);
    public Task ShareItem(EchoMediaItem item) => _metadata.ShareItem(item);

    public Task<IReadOnlyList<Playlist>> ListEditablePlaylists() => _metadata.ListEditablePlaylists();
    public Task<string> CreatePlaylist(string title, string? description = null) => _metadata.CreatePlaylist(title, description);
    public Task DeletePlaylist(string id) => _metadata.DeletePlaylist(id);
    public Task EditPlaylistMetadata(string id, string title, string? description) => _metadata.EditPlaylistMetadata(id, title, description);
    public Task AddTracksToPlaylist(string id, IReadOnlyList<Track> tracks) => _metadata.AddTracksToPlaylist(id, tracks);
    public Task RemoveTracksFromPlaylist(string id, IReadOnlyList<Track> tracks) => _metadata.RemoveTracksFromPlaylist(id, tracks);
    public Task MoveTrackInPlaylist(string id, int from, int to) => _metadata.MoveTrackInPlaylist(id, from, to);

    // ---------- Audio resolution (the Combine core) ----------

    public async Task<LoadedStreamable> LoadStreamableMedia(Streamable streamable)
    {
        // Fast path: the descriptor already belongs to an audio provider
        // (its own track id, or a direct http(s) URL it accepts).
        foreach (var provider in _audioProviders)
        {
            if (!IsForProvider(provider, streamable.Id)) continue;
            try { return await provider.LoadStreamableMedia(streamable); }
            catch (EchoException) { /* try next / metadata path below */ }
        }

        // Metadata path: streamable.Id is the metadata track's Id.
        Track metadataTrack;
        try { metadataTrack = await _metadata.LoadTrack(streamable.Id); }
        catch (EchoException ex)
        {
            throw new EchoException($"Combine: cannot load metadata track '{streamable.Id}': {ex.Message}");
        }
        if (metadataTrack.Id != streamable.Id)
            throw new EchoException($"Combine: {_metadata.Metadata.Name} does not own track '{streamable.Id}'");

        var query = BuildMatchQuery(metadataTrack);
        var sources = new List<StreamableSource>();
        foreach (var provider in _audioProviders)
        {
            var candidate = await FindBestMatchAsync(provider, query, metadataTrack);
            if (candidate is null || candidate.Streamables.Count == 0) continue;
            try
            {
                var loaded = await provider.LoadStreamableMedia(candidate.Streamables[0]);
                sources.AddRange(loaded.Sources);
                if (_firstAvailable && sources.Count > 0) break;
            }
            catch (EchoException) { /* provider matched nothing playable: try next */ }
        }

        if (sources.Count == 0)
            throw new EchoException(
                $"Combine: no audio provider found a playable match for '{metadataTrack.Title}' " +
                $"(metadata: {_metadata.Metadata.Name}; audio: {string.Join(", ", _audioProviders.Select(a => a.Metadata.Name))})");

        return new LoadedStreamable(StreamableMediaType.Server, sources);
    }

    private static bool IsForProvider(IMusicExtensionClient provider, string streamableId) =>
        streamableId.StartsWith(provider.Metadata.Id + ":", StringComparison.OrdinalIgnoreCase)
        || streamableId.StartsWith("http", StringComparison.OrdinalIgnoreCase);

    /// <summary>Best audio-provider candidate for a metadata track, or null.</summary>
    private async Task<Track?> FindBestMatchAsync(IMusicExtensionClient provider, string query, Track metadataTrack)
    {
        var metaNorm = NormalizeTitle(metadataTrack.Title);

        try
        {
            var items = await provider.LoadQuickSearch(query);
            var best = items
                .Select(i => (item: i, score: ScoreTitle(i.Title, metaNorm)))
                .Where(x => x.score > 0)
                .OrderByDescending(x => x.score)
                .FirstOrDefault();
            if (best.item is not null)
            {
                var loaded = await provider.LoadTrack(best.item.Id);
                if (loaded.Streamables.Count > 0) return loaded;
            }
        }
        catch (EchoException) { /* fall through to search feed */ }

        try
        {
            var feed = await provider.LoadSearchFeed(query);
            var data = await feed.GetPagedData(feed.Tabs.FirstOrDefault());
            var shelves = await data.PagedData.LoadAll();
            var tracks = shelves
                .SelectMany(s => (IEnumerable<Track>)(s.Tracks ?? s.Items?.OfType<Track>() ?? Array.Empty<Track>()))
                .Where(t => t.Streamables.Count > 0)
                .ToList();
            return tracks
                .Select(t => (track: t, score: ScoreTitle(t.Title, metaNorm)))
                .Where(x => x.score > 0)
                .OrderByDescending(x => x.score)
                .Select(x => x.track)
                .FirstOrDefault();
        }
        catch (EchoException) { return null; }
    }

    private static int ScoreTitle(string candidateTitle, string normalizedMetaTitle)
    {
        var n = NormalizeTitle(candidateTitle);
        if (n.Length == 0 || normalizedMetaTitle.Length == 0) return 0;
        if (n == normalizedMetaTitle) return 2;
        if (normalizedMetaTitle.Length > 3 && (n.Contains(normalizedMetaTitle) || normalizedMetaTitle.Contains(n))) return 1;
        return 0;
    }

    /// <summary>Matching query for audio providers: feat-stripped title + first artist.</summary>
    public static string BuildMatchQuery(Track track)
    {
        var title = StripFeatures(track.Title);
        var artist = track.Artists.FirstOrDefault()?.Title ?? "";
        return artist.Length > 0 ? $"{title} {artist}" : title;
    }

    public static string StripFeatures(string title)
    {
        var s = FeatureBrackets.Replace(title, " ");
        s = FeatureSuffix.Replace(s, " ");
        return Regex.Replace(s, @"\s+", " ").Trim();
    }

    /// <summary>Port of the Android Combine title normalization used for matching.</summary>
    public static string NormalizeTitle(string title)
    {
        var s = StripFeatures(title).ToLowerInvariant();
        // Remove diacritics (Normalizer NFD equivalent).
        var decomposed = s.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
                sb.Append(ch);
        }
        s = NonAlnum.Replace(sb.ToString(), " ");
        return Regex.Replace(s, @"\s+", " ").Trim();
    }
}
