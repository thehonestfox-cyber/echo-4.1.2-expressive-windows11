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
