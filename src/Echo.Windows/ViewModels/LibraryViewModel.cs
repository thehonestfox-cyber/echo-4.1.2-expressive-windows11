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

    public LibraryViewModel(UnifiedExtensionClient unified, PlayerService player)
    {
        _unified = unified;
        _player = player;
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
            var feed = await _unified.LoadLibraryFeed();
            Tabs.Clear();
            foreach (var t in feed.Tabs) Tabs.Add(t);
            SelectedTab = Tabs.FirstOrDefault();
            await LoadTabAsync(feed, SelectedTab);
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
}
