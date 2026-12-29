using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Echo.Core.Clients;
using Echo.Core.Extensions;
using Echo.Core.Models;
using Echo.Core.Services;
using Echo.Windows.Services;

namespace Echo.Windows.ViewModels;

/// <summary>F05/F19-F27 — media details: load tracks, play/shuffle/radio, like/save/follow/hide/share/download.</summary>
public sealed partial class MediaDetailsViewModel : ObservableObject
{
    private readonly UnifiedExtensionClient _unified;
    private readonly OfflineExtensionClient _offline;
    private readonly PlayerService _player;
    private readonly DownloadService _downloads;

    public MediaDetailsViewModel(UnifiedExtensionClient unified, OfflineExtensionClient offline,
        PlayerService player, DownloadService downloads)
    {
        _unified = unified;
        _offline = offline;
        _player = player;
        _downloads = downloads;
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Item))
            {
                OnPropertyChanged(nameof(Title));
                OnPropertyChanged(nameof(Subtitle));
            }
        };
    }

    [ObservableProperty] private EchoMediaItem? _item;
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private string _errorText = "";
    [ObservableProperty] private bool _isLiked;
    [ObservableProperty] private bool _isSaved;

    public ObservableCollection<Track> Tracks { get; } = new();
    /// <summary>Unified editable playlists for the Save-to-playlist dialog (F27).</summary>
    public ObservableCollection<Playlist> Playlists { get; } = new();
    public string Title => Item?.Title ?? "";
    public string Subtitle => Item?.Subtitle ?? Item?.Description ?? "";

    public async Task LoadAsync(EchoMediaItem item)
    {
        Item = item;
        IsLoading = true;
        ErrorText = "";
        Tracks.Clear();
        try
        {
            IReadOnlyList<Track> loaded;
            if (item is Album a) loaded = await LoadAlbumTracksSafeAsync(a.Id);
            else if (item is Artist ar) loaded = await LoadArtistTracksSafeAsync(ar.Id);
            else if (item is Playlist p) loaded = await LoadPlaylistTracksSafeAsync(p.Id);
            else if (item is Track t) loaded = new[] { t };
            else loaded = Array.Empty<Track>();
            foreach (var t in loaded) Tracks.Add(t);
            if (item is Track) { /* single track page */ }
            await LoadPlaylistsAsync();
            _isLiked = await _unified.IsItemLiked(item.WithExtension(item.ExtensionId.Length > 0 ? item.ExtensionId : "offline"));
            _isSaved = await _unified.IsItemSaved(item);
            OnPropertyChanged(nameof(IsLiked));
            OnPropertyChanged(nameof(IsSaved));
        }
        catch (Exception ex) { ErrorText = ex.Message; }
        finally { IsLoading = false; }
    }

    // Offline first (local ids), then Unified delegation (extension ids like
    // spotify:album:...). Offline returns EMPTY feeds for unknown ids instead
    // of throwing, so an empty offline result must fall through to Unified.
    private async Task<IReadOnlyList<Track>> LoadAlbumTracksSafeAsync(string id)
    {
        try
        {
            var local = await LoadTracksFeed(_offline.LoadAlbumTracks(id));
            if (local.Count > 0) return local;
        }
        catch (EchoException) { }
        return await LoadTracksFeed(_unified.LoadAlbumTracks(id));
    }

    private async Task<IReadOnlyList<Track>> LoadPlaylistTracksSafeAsync(string id)
    {
        try
        {
            var local = await LoadTracksFeed(_offline.LoadPlaylistTracks(id));
            if (local.Count > 0) return local;
        }
        catch (EchoException) { }
        return await LoadTracksFeed(_unified.LoadPlaylistTracks(id));
    }

    private async Task<IReadOnlyList<Track>> LoadArtistTracksSafeAsync(string id)
    {
        try { return await LoadArtistTracks(id); }
        catch (EchoException)
        {
            var feed = await _unified.LoadArtistFeed(id);
            var data = await feed.GetPagedData(feed.Tabs.FirstOrDefault());
            var shelves = await data.PagedData.LoadAll();
            return shelves.SelectMany(s => s.Tracks ?? Array.Empty<Track>()).ToList();
        }
    }

    /// <summary>F27: adds a track to a Unified playlist (dialog in MediaDetailsPage).</summary>
    public async Task SaveTrackToPlaylistAsync(Track track, string playlistId) =>
        await _unified.AddTracksToPlaylist(playlistId, new[] { track });

    private async Task LoadPlaylistsAsync()
    {
        Playlists.Clear();
        foreach (var p in await _unified.ListEditablePlaylists()) Playlists.Add(p);
    }

    private static async Task<IReadOnlyList<Track>> LoadTracksFeed(Task<Feed<Track>> feedTask)
    {
        var feed = await feedTask;
        var data = await feed.GetPagedData(feed.Tabs.FirstOrDefault());
        return await data.PagedData.LoadAll();
    }

    private async Task<IReadOnlyList<Track>> LoadArtistTracks(string id)
    {
        var feed = await _offline.LoadArtistFeed(id);
        var data = await feed.GetPagedData(feed.Tabs.FirstOrDefault());
        var shelves = await data.PagedData.LoadAll();
        return shelves.SelectMany(s => s.Tracks ?? Array.Empty<Track>()).ToList();
    }

    [RelayCommand]
    private async Task PlayAll()
    {
        if (Tracks.Count > 0) await _player.PlayTracksAsync(Tracks.ToList(), 0);
    }

    [RelayCommand]
    private async Task ShuffleAll()
    {
        _player.Queue.Shuffle = true;
        if (Tracks.Count > 0) await _player.PlayTracksAsync(Tracks.ToList(), 0);
    }

    [RelayCommand]
    private async Task PlayTrack(Track? track)
    {
        if (track is null || Tracks.Count == 0) return;
        await _player.PlayTracksAsync(Tracks.ToList(), Math.Max(0, Tracks.IndexOf(track)));
    }

    [RelayCommand]
    private async Task StartRadio()
    {
        if (Item is null) return;
        var tracks = await _offline.LoadRadioTracks(new Radio(Item.Id, Item.Title));
        if (tracks.Count > 0) await _player.PlayTracksAsync(tracks.ToList(), 0);
    }

    [RelayCommand]
    private async Task ToggleLike()
    {
        if (Item is null) return;
        IsLiked = !IsLiked;
        await _unified.LikeItem(Item, IsLiked);
    }

    [RelayCommand]
    private async Task ToggleSave()
    {
        if (Item is null) return;
        IsSaved = !IsSaved;
        await _unified.SaveToLibrary(Item, IsSaved);
    }

    [RelayCommand]
    private async Task DownloadTrack(Track? track)
    {
        if (track is null) return;
        await _downloads.DownloadAsync(track, Item?.Id, Item?.Title);
    }

    [RelayCommand]
    private async Task DownloadAll()
    {
        foreach (var t in Tracks) await _downloads.DownloadAsync(t, Item?.Id, Item?.Title);
    }
}
