using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Echo.Core.Services;

namespace Echo.Windows.ViewModels;

/// <summary>F13/F43 — Downloads page state (Downloader mirror).</summary>
public sealed partial class DownloadsViewModel : ObservableObject
{
    private readonly DownloadService _downloads;

    public DownloadsViewModel(DownloadService downloads)
    {
        _downloads = downloads;
    }

    public DownloadService Service => _downloads;
    public System.Collections.ObjectModel.ObservableCollection<DownloadEntry> Entries => _downloads.Entries;

    [RelayCommand]
    private void CancelAll() => _downloads.CancelAll();

    [RelayCommand]
    private void Cancel(DownloadEntry? entry)
    {
        if (entry is not null) _downloads.Cancel(entry.Id);
    }

    [RelayCommand]
    private async Task Restart(DownloadEntry? entry)
    {
        if (entry is not null) await _downloads.RestartAsync(entry);
    }

    [RelayCommand]
    private void Delete(DownloadEntry? entry)
    {
        if (entry is not null) _downloads.DeleteDownload(entry.Id);
    }
}
