using Echo.Core.Helpers;

namespace Echo.Core.Models;

/// <summary>Mirror of common/models/Feed.kt + Tab.kt + Shelf.kt.</summary>
public sealed record Tab(string Id, string Title, bool IsSort = false);

public sealed record FeedButtons(
    bool ShowSearch = true,
    bool ShowSort = true,
    bool ShowPlayAndShuffle = false,
    IReadOnlyList<Track>? CustomTrackList = null);

public sealed record FeedData<T>(PagedData<T> PagedData, FeedButtons? Buttons = null, string? Background = null);

public sealed record Feed<T>(IReadOnlyList<Tab> Tabs, Func<Tab?, Task<FeedData<T>>> GetPagedData)
{
    public IReadOnlyList<Tab> NotSortTabs => Tabs.Where(t => !t.IsSort).ToList();
}

public enum ShelfKind { Lists, Media, Grid, Category, Header, Video, VideoHorizontal, Empty, Error, LoginRequired, Loading }

public sealed record Shelf(
    ShelfKind Kind,
    string? Title = null,
    IReadOnlyList<EchoMediaItem>? Items = null,
    IReadOnlyList<Track>? Tracks = null,
    string? Message = null)
{
    public static Shelf Media(string title, IEnumerable<EchoMediaItem> items) =>
        new(ShelfKind.Media, title, items.ToList());
    public static Shelf ListsOfTracks(string title, IEnumerable<Track> tracks) =>
        new(ShelfKind.Lists, title, null, tracks.ToList());
    public static Shelf Empty(string message = "Nothing here") => new(ShelfKind.Empty, Message: message);
    public static Shelf Error(string message) => new(ShelfKind.Error, Message: message);
    public static Shelf LoginRequired() => new(ShelfKind.LoginRequired, Message: "Login required");
}

public sealed record QuickSearchItem(string Id, string Title, string? Cover = null, string? Subtitle = null);

public sealed record Lyrics(
    IReadOnlyList<LyricsLine> Lines,
    string? SourceExtensionId = null)
{
    public static Lyrics Simple(string text, string? ext = null) => new(
        text.Split('\n').Select(l => new LyricsLine(null, l)).ToList(), ext);
    public static readonly Lyrics None = new(Array.Empty<LyricsLine>());
}

public readonly record struct LyricsLine(long? TimeMs, string Text);

public sealed record DateParts(int Year, int? Month = null, int? Day = null)
{
    public override string ToString() =>
        Month is null ? Year.ToString() :
        Day is null ? $"{Year:D4}-{Month:D2}" : $"{Year:D4}-{Month:D2}-{Day:D2}";
}
