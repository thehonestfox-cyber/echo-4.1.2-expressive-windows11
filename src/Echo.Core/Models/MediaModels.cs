using System.Text.Json.Serialization;

namespace Echo.Core.Models;

/// <summary>Mirror of common/models/EchoMediaItem.kt (sealed media items).</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "kind")]
[JsonDerivedType(typeof(Track), "track")]
[JsonDerivedType(typeof(Album), "album")]
[JsonDerivedType(typeof(Artist), "artist")]
[JsonDerivedType(typeof(Playlist), "playlist")]
[JsonDerivedType(typeof(User), "user")]
public abstract record EchoMediaItem
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public string? Cover { get; init; }
    public string? Description { get; init; }
    public string? Background { get; init; }
    public string? Subtitle { get; init; }
    public Dictionary<string, string> Extras { get; init; } = new();
    public bool IsExplicit { get; init; }
    public bool IsRadioSupported { get; init; } = true;
    public bool IsFollowable { get; init; }
    public bool IsSaveable { get; init; } = true;
    public bool IsLikeable { get; init; } = true;
    public bool IsHideable { get; init; } = true;
    public bool IsShareable { get; init; } = true;

    /// <summary>Extension id that owns this item (Android stores it in extras).</summary>
    [JsonIgnore]
    public string ExtensionId => Extras.TryGetValue("extension_id", out var v) ? v : "";

    public EchoMediaItem WithExtension(string extensionId) =>
        this with { Extras = new Dictionary<string, string>(Extras) { ["extension_id"] = extensionId } };
}

public enum TrackType { Song, Podcast, VideoSong, Video, HorizontalVideo }
public enum PlayableState { Yes, RegionLocked, NoCopyright, AgeRestricted, NotAvailable }

public sealed record Track : EchoMediaItem
{
    public TrackType Type { get; init; } = TrackType.Song;
    public List<Artist> Artists { get; init; } = new();
    public Album? Album { get; init; }
    public long? DurationMs { get; init; }
    public long? PlayedDurationMs { get; init; }
    public long? Plays { get; init; }
    public string? ReleaseDate { get; init; }
    public List<string> Genres { get; init; } = new();
    public string? Isrc { get; init; }
    public long? AlbumOrderNumber { get; init; }
    public long? AlbumDiscNumber { get; init; }
    public bool IsPlayable => Playable == PlayableState.Yes;
    public PlayableState Playable { get; init; } = PlayableState.Yes;
    public List<Streamable> Streamables { get; init; } = new();
}

public enum AlbumType { Album, Single, EP, Playlist }

public sealed record Album : EchoMediaItem
{
    public AlbumType Type { get; init; } = AlbumType.Album;
    public List<Artist> Artists { get; init; } = new();
    public string? ReleaseDate { get; init; }
    public long? TrackCount { get; init; }
    public long? DurationMs { get; init; }
}

public sealed record Artist : EchoMediaItem
{
    public string? BackgroundCover { get; init; }
}

public sealed record Playlist : EchoMediaItem
{
    public bool IsEditable { get; init; }
    public bool IsFolder { get; init; }
    public long? TrackCount { get; init; }
    public long? DurationMs { get; init; }
    public List<Artist> Authors { get; init; } = new();
    public string? Privacy { get; init; }
}

public sealed record User : EchoMediaItem
{
    public string? Handle { get; init; }
}

/// <summary>Mirror of common/models/Streamable.kt.</summary>
public sealed record Streamable(string Id, int Quality, StreamableMediaType Type, string? Title = null)
{
    public Dictionary<string, string> Extras { get; init; } = new();
}

public enum StreamableMediaType { Server, Background, Subtitle }

public sealed record StreamableSource(string Url, Dictionary<string, string>? Headers = null);

public sealed record LoadedStreamable(
    StreamableMediaType Kind,
    IReadOnlyList<StreamableSource> Sources,
    bool Merged = true,
    string? SubtitleUrl = null);

public sealed record Chapter(string Title, long StartMs, long? EndMs = null);
public sealed record Radio(string Id, string Title, string? Cover = null);
