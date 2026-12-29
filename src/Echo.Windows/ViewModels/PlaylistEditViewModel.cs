using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Echo.Core.Extensions;
using Echo.Core.Models;

namespace Echo.Windows.ViewModels;

/// <summary>F25/F26 — playlist editor (Unified editable playlists + track search from Offline).</summary>
public sealed partial class PlaylistEditViewModel : ObservableObject
{
    private readonly UnifiedExtensionClient _unified;
    private readonly OfflineExtensionClient _offline;

    public PlaylistEditViewModel(UnifiedExtensionClient unified, OfflineExtensionClient offline)
    {
        _unified = unified;
        _offline = offline;
    }

    [ObservableProperty] private string _playlistId = "";
    [ObservableProperty] private string _title = "";
    [ObservableProperty] private string _errorText = "";
    [ObservableProperty] private string _searchQuery = "";

    public ObservableCollection<Track> Tracks { get; } = new();
    public ObservableCollection<Track> SearchResults { get; } = new();

    public async Task LoadAsync(string playlistId)
    {
        PlaylistId = playlistId;
        Tracks.Clear();
        try
        {
            var feed = await _unified.LoadPlaylistTracks(playlistId);
            var data = await feed.GetPagedData(feed.Tabs.FirstOrDefault());
            foreach (var t in await data.PagedData.LoadAll()) Tracks.Add(t);
            var playlists = await _unified.ListEditablePlaylists();
            Title = playlists.FirstOrDefault(p => p.Id == playlistId)?.Title ?? "";
        }
        catch (Exception ex) { ErrorText = ex.Message; }
    }

    [RelayCommand]
    private async Task SaveTitle()
    {
        if (PlaylistId.Length == 0) return;
        await _unified.EditPlaylistMetadata(PlaylistId, Title, null);
    }

    [RelayCommand]
    private async Task Search()
    {
        SearchResults.Clear();
        foreach (var t in _offline.SearchTracks(SearchQuery).Take(30)) SearchResults.Add(t);
    }

    [RelayCommand]
    private async Task AddTrack(Track? track)
    {
        if (track is null || PlaylistId.Length == 0) return;
        await _unified.AddTracksToPlaylist(PlaylistId, new[] { track });
        Tracks.Add(track);
    }

    [RelayCommand]
    private async Task RemoveTrack(Track? track)
    {
        if (track is null || PlaylistId.Length == 0) return;
        await _unified.RemoveTracksFromPlaylist(PlaylistId, new[] { track });
        Tracks.Remove(track);
    }

    [RelayCommand]
    private async Task MoveUp(Track? track)
    {
        if (track is null) return;
        int i = Tracks.IndexOf(track);
        if (i <= 0) return;
        await _unified.MoveTrackInPlaylist(PlaylistId, i, i - 1);
        Tracks.Move(i, i - 1);
    }

    [RelayCommand]
    private async Task MoveDown(Track? track)
    {
        if (track is null) return;
        int i = Tracks.IndexOf(track);
        if (i < 0 || i >= Tracks.Count - 1) return;
        await _unified.MoveTrackInPlaylist(PlaylistId, i, i + 1);
        Tracks.Move(i, i + 1);
    }
}
