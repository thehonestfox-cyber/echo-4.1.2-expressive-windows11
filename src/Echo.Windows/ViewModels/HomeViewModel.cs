using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Echo.Core.Clients;
using Echo.Core.Extensions;
using Echo.Core.Models;
using Echo.Core.Services;
using Echo.Windows.Services;

namespace Echo.Windows.ViewModels;

/// <summary>F01/F37 — Home feed (shelves + tabs + sort), mirrors FeedViewModel.</summary>
public sealed partial class HomeViewModel : ObservableObject
{
    private readonly UnifiedExtensionClient _unified;
    private readonly PlayerService _player;
    private Feed<Shelf>? _feed;
    private bool _suppressTabLoad;

    public HomeViewModel(UnifiedExtensionClient unified, PlayerService player)
    {
        _unified = unified;
        _player = player;
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SelectedSort)) _ = LoadAsync();
            else if (e.PropertyName == nameof(SelectedTab) && !_suppressTabLoad
                && _feed is not null && SelectedTab is not null)
                _ = LoadTabSafeAsync();
        };
    }

    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private string _errorText = "";
    [ObservableProperty] private Tab? _selectedTab;

    public ObservableCollection<Shelf> Shelves { get; } = new();
    public ObservableCollection<Tab> Tabs { get; } = new();
    public ObservableCollection<string> SortOptions { get; } = new() { "Default", "Title A-Z", "Title Z-A" };

    /// <summary>Time-of-day greeting (Android home header parity).</summary>
    public string Greeting { get; } = DateTime.Now.Hour switch
    {
        < 12 => "Good morning",
        < 18 => "Good afternoon",
        _ => "Good evening",
    };
    [ObservableProperty] private string _selectedSort = "Default";

    [RelayCommand]
    public async Task LoadAsync()
    {
        IsLoading = true;
        ErrorText = "";
        try
        {
            _feed = await _unified.LoadHomeFeed();
            Tabs.Clear();
            foreach (var t in _feed.NotSortTabs) Tabs.Add(t);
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
        var shelves = await data.PagedData.LoadAll();
        foreach (var shelf in ApplySort(shelves)) Shelves.Add(shelf);
    }

    private async Task LoadTabSafeAsync()
    {
        if (_feed is null) return;
        try { await LoadTabAsync(_feed, SelectedTab); }
        catch (Exception ex) { ErrorText = ex.Message; }
    }

    private IEnumerable<Shelf> ApplySort(IEnumerable<Shelf> shelves) => SelectedSort switch
    {
        "Title A-Z" => shelves.Select(s => s with
        {
            Items = s.Items?.OrderBy(i => i.Title, StringComparer.OrdinalIgnoreCase).ToList(),
            Tracks = s.Tracks?.OrderBy(t => t.Title, StringComparer.OrdinalIgnoreCase).ToList(),
        }),
        "Title Z-A" => shelves.Select(s => s with
        {
            Items = s.Items?.OrderByDescending(i => i.Title, StringComparer.OrdinalIgnoreCase).ToList(),
            Tracks = s.Tracks?.OrderByDescending(t => t.Title, StringComparer.OrdinalIgnoreCase).ToList(),
        }),
        _ => shelves,
    };


    [RelayCommand]
    private async Task PlayTrack(Track? track)
    {
        if (track is null) return;
        var queue = Shelves.SelectMany(s => s.Tracks ?? Array.Empty<Track>()).Distinct().ToList();
        if (queue.Count == 0) queue = new List<Track> { track };
        int idx = Math.Max(0, queue.IndexOf(track));
        await _player.PlayTracksAsync(queue, idx);
    }

    [RelayCommand]
    private async Task PlayShelf(string? title)
    {
        var shelf = Shelves.FirstOrDefault(s => s.Title == title);
        var tracks = shelf?.Tracks?.ToList()
            ?? shelf?.Items?.OfType<Track>().ToList();
        if (tracks is { Count: > 0 }) await _player.PlayTracksAsync(tracks, 0);
    }
}
