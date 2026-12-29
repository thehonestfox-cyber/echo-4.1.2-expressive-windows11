using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Echo.Core.Extensions;
using Echo.Core.Models;
using Echo.Windows.Services;

namespace Echo.Windows.ViewModels;

/// <summary>F02/F18/F38/F44 — Library feed (Unified tabs: liked/saved/playlists/history/downloads).</summary>
public sealed partial class LibraryViewModel : ObservableObject
{
    private readonly UnifiedExtensionClient _unified;
    private readonly PlayerService _player;
    private Feed<Shelf>? _feed;
    private bool _suppressTabLoad;

    public LibraryViewModel(UnifiedExtensionClient unified, PlayerService player)
    {
        _unified = unified;
        _player = player;
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SelectedTab) && !_suppressTabLoad
                && _feed is not null && SelectedTab is not null)
                _ = LoadTabSafeAsync();
        };
    }

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private string _errorText = "";
    [ObservableProperty] private Tab? _selectedTab;

    public ObservableCollection<Shelf> Shelves { get; } = new();
    public ObservableCollection<Tab> Tabs { get; } = new();
    public ObservableCollection<Track> LikedTracks { get; } = new();

    [RelayCommand]
    public async Task LoadAsync()
    {
        IsLoading = true;
        ErrorText = "";
        try
        {
            _feed = await _unified.LoadLibraryFeed();
            Tabs.Clear();
            foreach (var t in _feed.Tabs) Tabs.Add(t);
            _suppressTabLoad = true;
            SelectedTab = Tabs.FirstOrDefault();
            _suppressTabLoad = false;
            await LoadTabSafeAsync();
        }
        catch (Exception ex) { ErrorText = ex.Message; }
        finally { IsLoading = false; }
    }

    private async Task LoadTabAsync(Feed<Shelf> feed, Tab? tab)
    {
        Shelves.Clear();
        var data = await feed.GetPagedData(tab);
        foreach (var shelf in await data.PagedData.LoadAll()) Shelves.Add(shelf);
    }

    private async Task LoadTabSafeAsync()
    {
        if (_feed is null) return;
        try { await LoadTabAsync(_feed, SelectedTab); }
        catch (Exception ex) { ErrorText = ex.Message; }
    }

    /// <summary>F25: creates a Unified playlist (dialog in LibraryPage).</summary>
    public async Task CreatePlaylistAsync(string title)
    {
        if (string.IsNullOrWhiteSpace(title)) return;
        await _unified.CreatePlaylist(title.Trim());
        await LoadAsync();
    }

    [RelayCommand]
    private async Task PlayTrack(Track? track)
    {
        if (track is null) return;
        var queue = Shelves.SelectMany(s => s.Tracks ?? Array.Empty<Track>()).Distinct().ToList();
        if (queue.Count == 0) queue = new List<Track> { track };
        await _player.PlayTracksAsync(queue, Math.Max(0, queue.IndexOf(track)));
    }

    /// <summary>Direct play from a playlist/album card (reference card play button).</summary>
    [RelayCommand]
    private async Task PlayItem(EchoMediaItem? item)
    {
        if (item is null) return;
        try
        {
            var tracks = item switch
            {
                Playlist p => await LoadTracksFeed(_unified.LoadPlaylistTracks(p.Id)),
                Album a => await LoadTracksFeed(_unified.LoadAlbumTracks(a.Id)),
                _ => Array.Empty<Track>(),
            };
            if (tracks.Count > 0) await _player.PlayTracksAsync(tracks.ToList(), 0);
            else ErrorText = "Nothing playable in this item";
        }
        catch (Exception ex) { ErrorText = ex.Message; }
    }

    private static async Task<IReadOnlyList<Track>> LoadTracksFeed(Task<Feed<Track>> feedTask)
    {
        var feed = await feedTask;
        var data = await feed.GetPagedData(feed.Tabs.FirstOrDefault());
        return await data.PagedData.LoadAll();
    }
}
