using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Echo.Core.Extensions;
using Echo.Core.Models;
using Echo.Windows.Services;

namespace Echo.Windows.ViewModels;

/// <summary>Home page — local files only. Reads the Offline extension's
/// local home feed directly: no provider checks, tabs, merging or error
/// shelves (K20).</summary>
public sealed partial class HomeViewModel : ObservableObject
{
    private readonly OfflineExtensionClient _offline;
    private readonly PlayerService _player;

    public HomeViewModel(OfflineExtensionClient offline, PlayerService player)
    {
        _offline = offline;
        _player = player;
    }

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private string _errorText = "";

    public ObservableCollection<Shelf> Shelves { get; } = new();

    /// <summary>Time-of-day greeting (Android home header parity).</summary>
    public string Greeting { get; } = DateTime.Now.Hour switch
    {
        < 12 => "Good morning",
        < 18 => "Good afternoon",
        _ => "Good evening",
    };

    [RelayCommand]
    public async Task LoadAsync()
    {
        IsLoading = true;
        ErrorText = "";
        try
        {
            var feed = await _offline.LoadHomeFeed();
            var data = await feed.GetPagedData(feed.Tabs.FirstOrDefault());
            var shelves = await data.PagedData.LoadAll();
            Shelves.Clear();
            foreach (var shelf in shelves)
            {
                bool empty = (shelf.Tracks is null || shelf.Tracks.Count == 0)
                    && (shelf.Items is null || shelf.Items.Count == 0);
                if (!empty) Shelves.Add(shelf);
            }
        }
        catch (Exception ex) { ErrorText = ex.Message; }
        finally { IsLoading = false; }
    }

    [RelayCommand]
    private async Task PlayTrack(Track? track)
    {
        if (track is null) return;
        var queue = Shelves.SelectMany(s => s.Tracks ?? Array.Empty<Track>()).Distinct().ToList();
        if (queue.Count == 0) queue = new List<Track> { track };
        int idx = Math.Max(0, queue.IndexOf(track));
        await _player.PlayTracksAsync(queue, idx);
    }
}
