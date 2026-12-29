using Echo.Core.Models;

namespace Echo.Core.Clients;

/// <summary>Mirror of common/helpers/ClientException.kt.</summary>
public class EchoException(string message) : Exception(message);
public sealed class ClientException(string message) : EchoException(message)
{
    public static ClientException NotSupported(string feature = "") =>
        new($"Not supported: {feature}");
    public static ClientException LoginRequired(string ext = "") =>
        new($"Login required{(ext.Length > 0 ? " in " + ext : "")}");
    public static ClientException Unauthorized(string ext = "") =>
        new($"Unauthorized{(ext.Length > 0 ? " in " + ext : "")}");
}

/// <summary>Form login mirror (LoginClient.Form / InputField).</summary>
public sealed record LoginInputField(string Key, string Label, string Type = "text", bool Required = true);
public sealed record LoginForm(string ExtensionId, IReadOnlyList<LoginInputField> Fields);

/// <summary>
/// Mirror of the 27 common/clients interfaces collapsed into the capability
/// surface of a MusicExtension (F01-F44). Implementations MUST throw
/// <see cref="ClientException.NotSupported"/> (via <see cref="Supports"/> flags)
/// for features they do not provide — exactly like the Kotlin clients.
/// </summary>
public interface IMusicExtensionClient
{
    ExtensionMetadata Metadata { get; }
    bool SupportsHomeFeed => false;
    bool SupportsLibraryFeed => false;
    bool SupportsSearchFeed => false;
    bool SupportsQuickSearch => false;
    bool SupportsLogin => false;
    bool SupportsRadio => false;
    bool SupportsLyrics => false;
    bool SupportsLike => false;
    bool SupportsSave => false;
    bool SupportsFollow => false;
    bool SupportsHide => false;
    bool SupportsShare => false;
    bool SupportsDownload => false;
    bool SupportsPlaylistEdit => false;

    Task<Feed<Shelf>> LoadHomeFeed() => throw ClientException.NotSupported("HomeFeed");
    Task<Feed<Shelf>> LoadLibraryFeed() => throw ClientException.NotSupported("LibraryFeed");
    Task<Feed<Shelf>> LoadSearchFeed(string query) => throw ClientException.NotSupported("SearchFeed");
    Task<IReadOnlyList<QuickSearchItem>> LoadQuickSearch(string query) =>
        throw ClientException.NotSupported("QuickSearch");

    Task<Track> LoadTrack(string id) => throw ClientException.NotSupported("Track");
    Task<LoadedStreamable> LoadStreamableMedia(Streamable streamable) =>
        throw ClientException.NotSupported("StreamableMedia");

    Task<Album> LoadAlbum(string id) => throw ClientException.NotSupported("Album");
    Task<Feed<Track>> LoadAlbumTracks(string id) => throw ClientException.NotSupported("AlbumTracks");
    Task<Artist> LoadArtist(string id) => throw ClientException.NotSupported("Artist");
    Task<Feed<Shelf>> LoadArtistFeed(string id) => throw ClientException.NotSupported("ArtistFeed");
    Task<Playlist> LoadPlaylist(string id) => throw ClientException.NotSupported("Playlist");
    Task<Feed<Track>> LoadPlaylistTracks(string id) => throw ClientException.NotSupported("PlaylistTracks");

    Task LaunchRadio(EchoMediaItem item) => throw ClientException.NotSupported("Radio");
    Task<IReadOnlyList<Track>> LoadRadioTracks(Radio radio) => throw ClientException.NotSupported("RadioTracks");

    Task<Lyrics> LoadLyrics(Track track) => throw ClientException.NotSupported("Lyrics");
    Task<IReadOnlyList<Lyrics>> SearchLyrics(Track track) => throw ClientException.NotSupported("LyricsSearch");
    Task<IReadOnlyList<Chapter>> LoadChapters(Track track) => throw ClientException.NotSupported("Chapters");

    Task LikeItem(EchoMediaItem item, bool like) => throw ClientException.NotSupported("Like");
    Task<bool> IsItemLiked(EchoMediaItem item) => throw ClientException.NotSupported("Like");
    Task SaveToLibrary(EchoMediaItem item, bool save) => throw ClientException.NotSupported("Save");
    Task<bool> IsItemSaved(EchoMediaItem item) => throw ClientException.NotSupported("Save");
    Task FollowItem(EchoMediaItem item, bool follow) => throw ClientException.NotSupported("Follow");
    Task<bool> IsFollowing(EchoMediaItem item) => throw ClientException.NotSupported("Follow");
    Task HideItem(EchoMediaItem item, bool hide) => throw ClientException.NotSupported("Hide");
    Task<bool> IsItemHidden(EchoMediaItem item) => throw ClientException.NotSupported("Hide");
    Task ShareItem(EchoMediaItem item) => throw ClientException.NotSupported("Share");

    // Playlist editing
    Task<IReadOnlyList<Playlist>> ListEditablePlaylists() => throw ClientException.NotSupported("PlaylistEdit");
    Task<string> CreatePlaylist(string title, string? description = null) => throw ClientException.NotSupported("PlaylistEdit");
    Task DeletePlaylist(string id) => throw ClientException.NotSupported("PlaylistEdit");
    Task EditPlaylistMetadata(string id, string title, string? description) => throw ClientException.NotSupported("PlaylistEdit");
    Task AddTracksToPlaylist(string id, IReadOnlyList<Track> tracks) => throw ClientException.NotSupported("PlaylistEdit");
    Task RemoveTracksFromPlaylist(string id, IReadOnlyList<Track> tracks) => throw ClientException.NotSupported("PlaylistEdit");
    Task MoveTrackInPlaylist(string id, int from, int to) => throw ClientException.NotSupported("PlaylistEdit");

    // Download (Misc DownloadClient)
    Task<LoadedStreamable> ResolveDownloadMedia(Track track) => throw ClientException.NotSupported("Download");

    // Login
    Task<bool> IsLoggedIn() => Task.FromResult(false);
    Task<IReadOnlyList<ExtensionUser>> GetUsers() => Task.FromResult<IReadOnlyList<ExtensionUser>>(Array.Empty<ExtensionUser>());
    Task LoginWithForm(IReadOnlyDictionary<string, string> values) => throw ClientException.NotSupported("Login");
    Task Logout() => Task.CompletedTask;

    // Extension-declared settings (SettingsChangeListenerClient)
    IReadOnlyList<SettingItem> GetSettingItems() => Array.Empty<SettingItem>();
    Task OnSettingsChanged(IReadOnlyDictionary<string, object?> values) => Task.CompletedTask;
}

public interface ILyricsExtensionClient
{
    ExtensionMetadata Metadata { get; }
    Task<Lyrics> LoadLyrics(Track track);
    Task<IReadOnlyList<Lyrics>> SearchLyrics(Track track);
}

public interface ITrackerExtensionClient
{
    ExtensionMetadata Metadata { get; }
    Task OnTrackChanged(Track track);
    Task OnMarkAsPlayed(Track track, long playedMs);
    Task OnPlayingStateChanged(bool isPlaying);
    long GetMarkAsPlayedDuration(Track track) => 30_000;
}
