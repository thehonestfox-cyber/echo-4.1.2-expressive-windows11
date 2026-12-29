using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Echo.Core.Clients;
using Echo.Core.Extensions;
using Echo.Core.Models;
using Echo.Windows.Services;

namespace Echo.Windows.ViewModels;

/// <summary>F03/F04/F36 — SearchFeed + QuickSearch + query history.</summary>
public sealed partial class SearchViewModel : ObservableObject
{
    private readonly UnifiedExtensionClient _unified;
    private readonly OfflineExtensionClient _offline;
    private readonly PlayerService _player;

    public SearchViewModel(UnifiedExtensionClient unified, OfflineExtensionClient offline, PlayerService player)
    {
        _unified = unified;
        _offline = offline;
        _player = player;
        LoadHistory();
    }

    [ObservableProperty] private string _query = "";
    [ObservableProperty] private bool _isLoading;
    [ObservableProperty] private string _errorText = "";

    public ObservableCollection<Shelf> Results { get; } = new();
    public ObservableCollection<QuickSearchItem> QuickResults { get; } = new();
    public ObservableCollection<string> History { get; } = new();

    private string HistoryPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Echo", "search_history.txt");

    private void LoadHistory()
    {
        try
        {
            if (File.Exists(HistoryPath))
                foreach (var line in File.ReadLines(HistoryPath).Where(l => !string.IsNullOrWhiteSpace(l)).Take(20))
                    History.Add(line.Trim());
        }
        catch { }
    }

    private void SaveHistory()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(HistoryPath)!);
            File.WriteAllLines(HistoryPath, History.Take(20));
        }
        catch { }
    }

    [RelayCommand]
    public async Task SearchAsync()
    {
        if (string.IsNullOrWhiteSpace(Query)) { Results.Clear(); QuickResults.Clear(); return; }
        IsLoading = true;
        ErrorText = "";
        try
        {
            if (!History.Contains(Query)) History.Insert(0, Query);
            SaveHistory();
            // Load EVERY provider tab (one per extension) and merge the
            // shelves — loading only the first tab silently hid all
            // network providers behind the (often empty) Offline results.
            var feed = await _unified.LoadSearchFeed(Query);
            Results.Clear();
            foreach (var tab in feed.Tabs)
            {
                try
                {
                    var data = await feed.GetPagedData(tab);
                    foreach (var shelf in await data.PagedData.LoadAll())
                    {
                        bool empty = shelf.Kind != ShelfKind.Error
                            && (shelf.Tracks is null || shelf.Tracks.Count == 0)
                            && (shelf.Items is null || shelf.Items.Count == 0);
                        if (empty) continue;
                        Results.Add(feed.Tabs.Count > 1 && !string.IsNullOrEmpty(shelf.Title)
                            ? shelf with { Title = $"{tab.Title}: {shelf.Title}" }
                            : shelf);
                    }
                }
                catch (EchoException) { /* one provider failing must not blank the search */ }
            }
            if (Results.Count == 0) ErrorText = $"No results for '{Query}'";
            QuickResults.Clear();
            foreach (var item in await _unified.LoadQuickSearch(Query)) QuickResults.Add(item);
        }
        catch (Exception ex) { ErrorText = ex.Message; }
        finally { IsLoading = false; }
    }

    /// <summary>Finds a quick-search item in the local library (no network).</summary>
    public Track? FindOfflineTrack(string id) =>
        _offline.Tracks.FirstOrDefault(t => t.Id == id);

    /// <summary>Loads a quick-search item through the owning extension (network).</summary>
    public async Task<Track?> LoadRemoteTrackAsync(string id)
    {
        try { return await _unified.LoadTrack(id); }
        catch (EchoException) { return null; }
    }

    [RelayCommand]
    private async Task PlayTrack(Track? track)
    {
        if (track is null) return;
        await _player.PlayTracksAsync(new[] { track }, 0);
    }

    [RelayCommand]
    private void ClearHistory() { History.Clear(); SaveHistory(); }
}
