using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Echo.Core.Clients;
using Echo.Core.Models;
using Echo.Core.Services;
using Echo.Windows.Services;
using Microsoft.UI.Dispatching;

namespace Echo.Windows.ViewModels;

/// <summary>F07-F12/F40 — binds PlayerPage + mini-player to PlayerService.</summary>
public sealed partial class PlayerViewModel : ObservableObject
{
    private readonly PlayerService _player;
    private readonly DispatcherQueue? _dispatcher;

    public PlayerViewModel(PlayerService player)
    {
        _player = player;
        _player.Volume = 0.85;
        _dispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
        _player.CurrentTrackChanged += track => Run(() =>
        {
            ErrorText = "";
            PositionSeconds = 0;
            PositionText = "00:00:00";
            CurrentTrack = track;
            QueueItems.Clear();
            foreach (var t in _player.Queue.Queue) QueueItems.Add(t);
            _ = LoadLyricsAsync();
        });
        _player.PlayStateChanged += playing => Run(() =>
        {
            IsPlaying = playing;
            if (playing) ErrorText = "";
        });
        _player.PositionChanged += pos => Run(() => { PositionText = Format(pos); PositionSeconds = pos.TotalSeconds; });
        _player.ErrorOccurred += msg => Run(() => ErrorText = msg);
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CurrentTrack)) OnCurrentTrackPropertyChanged();
            else if (e.PropertyName == nameof(Speed)) _player.QueueSettingsSpeed = Speed;
            else if (e.PropertyName == nameof(SleepSelection)) ApplySleep(SleepSelection);
            else if (e.PropertyName == nameof(Shuffle)) _player.Queue.Shuffle = Shuffle;
            else if (e.PropertyName == nameof(Volume)) _player.Volume = Volume;
        };
    }

    private void Run(Action action)
    {
        if (_dispatcher is null || _dispatcher.HasThreadAccess) action();
        else _dispatcher.TryEnqueue(() => action());
    }

    [ObservableProperty] private Track? _currentTrack;
    [ObservableProperty] private bool _isPlaying;
    [ObservableProperty] private string _positionText = "0:00";
    [ObservableProperty] private string _durationText = "0:00";
    [ObservableProperty] private string _errorText = "";
    [ObservableProperty] private string _lyricsText = "No lyrics";
    [ObservableProperty] private bool _shuffle;
    [ObservableProperty] private double _volume = 0.85;
    [ObservableProperty] private RepeatMode _repeat = RepeatMode.Off;
    [ObservableProperty] private double _speed = 1.0;
    [ObservableProperty] private double _positionSeconds;
    [ObservableProperty] private double _durationSeconds;
    [ObservableProperty] private string _sleepSelection = "Off";

    public ObservableCollection<Track> QueueItems { get; } = new();
    public PlayerService Service => _player;
    public IReadOnlyList<string> SleepOptions { get; } =
        new[] { "Off", "15 min", "30 min", "45 min", "1 hr", "End of track" };
    public IReadOnlyList<double> SpeedOptions { get; } =
        new[] { 0.5, 0.75, 1.0, 1.25, 1.5, 2.0 };

    public string Title => CurrentTrack?.Title ?? "Nothing playing";
    public string Artist => CurrentTrack?.Artists.FirstOrDefault()?.Title ?? "";
    public string AlbumTitle => CurrentTrack?.Album?.Title ?? "";

    private void OnCurrentTrackPropertyChanged()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Artist));
        OnPropertyChanged(nameof(AlbumTitle));
        DurationText = CurrentTrack?.DurationMs is { } d ? Format(TimeSpan.FromMilliseconds(d)) : "0:00";
        DurationSeconds = CurrentTrack?.DurationMs is { } dd ? dd / 1000.0 : Math.Max(1, _player.Duration.TotalSeconds);
        Shuffle = _player.Queue.Shuffle;
        Repeat = _player.Queue.Repeat;
    }

    [RelayCommand]
    private void TogglePlay() => _player.TogglePlayPause();

    [RelayCommand]
    private async Task Next() => await _player.NextAsync();

    [RelayCommand]
    private void Previous() => _player.Previous();

    [RelayCommand]
    private void ToggleShuffle()
    {
        _player.Queue.Shuffle = !_player.Queue.Shuffle;
        Shuffle = _player.Queue.Shuffle;
    }

    [RelayCommand]
    private void CycleRepeat()
    {
        _player.Queue.Repeat = _player.Queue.Repeat switch
        {
            RepeatMode.Off => RepeatMode.All,
            RepeatMode.All => RepeatMode.One,
            _ => RepeatMode.Off,
        };
        Repeat = _player.Queue.Repeat;
    }

    [RelayCommand]
    private void SeekToStart() => _player.Seek(TimeSpan.Zero);

    [RelayCommand]
    private void SeekToPosition() => _player.Seek(TimeSpan.FromSeconds(PositionSeconds));


    private void ApplySleep(string value)
    {
        _player.Queue.CancelSleepTimer();
        switch (value)
        {
            case "15 min": _player.Queue.StartSleepTimer(TimeSpan.FromMinutes(15)); break;
            case "30 min": _player.Queue.StartSleepTimer(TimeSpan.FromMinutes(30)); break;
            case "45 min": _player.Queue.StartSleepTimer(TimeSpan.FromMinutes(45)); break;
            case "1 hr": _player.Queue.StartSleepTimer(TimeSpan.FromHours(1)); break;
            case "End of track": _player.Queue.StartSleepAtTrackEnd(); break;
        }
    }

    [RelayCommand]
    private void PlayFromQueue(Track? track)
    {
        if (track is null) return;
        var queueList = _player.Queue.Queue;
        int idx = -1;
        for (int i = 0; i < queueList.Count; i++)
            if (queueList[i].Equals(track)) { idx = i; break; }
        if (idx >= 0) { _player.Queue.JumpTo(idx); _ = _player.PlayCurrentAsync(); }
    }

    [RelayCommand]
    private void RemoveFromQueue(Track? track)
    {
        if (track is null) return;
        var queueList = _player.Queue.Queue;
        int idx = -1;
        for (int i = 0; i < queueList.Count; i++)
            if (queueList[i].Equals(track)) { idx = i; break; }
        if (idx >= 0)
        {
            _player.Queue.RemoveAt(idx);
            QueueItems.Remove(track);
        }
    }

    private async Task LoadLyricsAsync()
    {
        var track = CurrentTrack;
        if (track is null) { LyricsText = "No lyrics"; return; }
        try
        {
            await Task.Delay(10);
            var lrcPath = FindSidecarLyrics(track);
            if (lrcPath is not null)
            {
                var parsed = LyricsParser.Parse(File.ReadAllText(lrcPath));
                LyricsText = string.Join("\n", parsed.Lines.Select(l => l.Text));
                return;
            }
            LyricsText = "No lyrics";
        }
        catch { LyricsText = "No lyrics"; }
    }

    /// <summary>Sidecar .lrc lookup: exact path, then "&lt;title&gt;.lrc", then any .lrc containing the title in the folder.</summary>
    private static string? FindSidecarLyrics(Track track)
    {
        try
        {
            if (File.Exists(track.Id + ".lrc")) return track.Id + ".lrc";
            var dir = Path.GetDirectoryName(track.Id);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return null;
            var byTitle = Path.Combine(dir, track.Title + ".lrc");
            if (File.Exists(byTitle)) return byTitle;
            return Directory.EnumerateFiles(dir, "*.lrc")
                .FirstOrDefault(f => Path.GetFileNameWithoutExtension(f)
                    .Contains(track.Title, StringComparison.OrdinalIgnoreCase));
        }
        catch { return null; }
    }

    public static string Format(TimeSpan ts) => ts.ToString(@"hh\:mm\:ss");
}
