using Echo.Core.Clients;
using Echo.Core.Models;
using Echo.Core.Services;
using Windows.Media;
using Windows.Media.Playback;
using Windows.Media.Core;
using Windows.Storage;

namespace Echo.Windows.Services;

/// <summary>
/// F06-F08/F34 — mirror of playback/PlayerService (Media3 MediaLibraryService)
/// on Windows: MediaPlayer + SystemMediaTransportControls (SMTC) instead of
/// MediaSession/notifications. Queue logic lives in Echo.Core.PlaybackQueue.
/// </summary>
public sealed class PlayerService : IDisposable
{
    private readonly MediaPlayer _player;
    private SystemMediaTransportControls? _smtc;
    private bool _isPlaying;

    private readonly QueueStateStore? _queueStore;

    /// <summary>Settings.KeepQueue gate (set from App).</summary>
    public Func<bool> KeepQueueEnabled { get; set; } = () => false;

    public PlayerService(QueueStateStore? queueStore = null)
    {
        _queueStore = queueStore;
        Queue = new PlaybackQueue();
        _player = new MediaPlayer
        {
            AutoPlay = false,
            AudioCategory = MediaPlayerAudioCategory.Media,
            AudioDeviceType = MediaPlayerAudioDeviceType.Multimedia,
        };
        _player.PlaybackSession.PlaybackStateChanged += (_, _) => UpdateState();
        _player.PlaybackSession.PositionChanged += (_, _) => PositionChanged?.Invoke(Position);
        _player.MediaEnded += (_, _) => OnMediaEnded();
        Queue.CurrentChanged += track =>
        {
            _ = TrackChangedHook?.Invoke(track);
            UpdateSmtcDisplay();
            CurrentTrackChanged?.Invoke(track);
            SaveQueue();
        };
        Queue.QueueChanged += SaveQueue;
    }

    public PlaybackQueue Queue { get; }
    public Track? CurrentTrack => Queue.Current;
    public bool IsPlaying => _isPlaying;
    public TimeSpan Position => _player.PlaybackSession.Position;
    public TimeSpan Duration => _player.PlaybackSession.NaturalDuration;

    public Func<Track, Task<LoadedStreamable>>? StreamResolver { get; set; }
    public Func<Track?, Task>? TrackChangedHook { get; set; }

    public event Action<Track?>? CurrentTrackChanged;
    public event Action<TimeSpan>? PositionChanged;
    public event Action<bool>? PlayStateChanged;
    public event Action<string>? ErrorOccurred;

    /// <summary>Attaches SMTC (needs the HWND — called from MainWindow).</summary>
    public void AttachSmtc(IntPtr hwnd)
    {
        try
        {
            _smtc = _player.SystemMediaTransportControls; // WinUI 3: SMTC lives on MediaPlayer
            _smtc.IsEnabled = true;
            _smtc.IsPlayEnabled = true;
            _smtc.IsPauseEnabled = true;
            _smtc.IsNextEnabled = true;
            _smtc.IsPreviousEnabled = true;
            _smtc.PlaybackStatus = MediaPlaybackStatus.Paused;
            _smtc.ButtonPressed += (sender, e) =>
            {
                switch (e.Button)
                {
                    case SystemMediaTransportControlsButton.Play: Play(); break;
                    case SystemMediaTransportControlsButton.Pause: Pause(); break;
                    case SystemMediaTransportControlsButton.Next: _ = NextAsync(); break;
                    case SystemMediaTransportControlsButton.Previous: Previous(); break;
                }
            };
        }
        catch { _smtc = null; /* SMTC unavailable in some hosts; playback still works */ }
        _ = hwnd;
    }

    private void SaveQueue()
    {
        if (_queueStore is null || !KeepQueueEnabled()) return;
        _queueStore.Save(Queue);
    }

    /// <summary>Restores the saved queue (keep-queue parity) without autoplaying.</summary>
    public void RestoreSavedQueue()
    {
        if (_queueStore is null || !KeepQueueEnabled()) return;
        var state = _queueStore.Load();
        if (state is null || state.Tracks.Count == 0) return;
        Queue.SetQueue(state.Tracks, Math.Clamp(state.Index, 0, state.Tracks.Count - 1));
        Queue.Shuffle = state.Shuffle;
        if (Enum.TryParse<RepeatMode>(state.Repeat, out var repeat)) Queue.Repeat = repeat;
    }

    public async Task PlayTracksAsync(IReadOnlyList<Track> tracks, int startIndex = 0)
    {
        Queue.SetQueue(tracks, startIndex);
        await PlayCurrentAsync();
    }

    public async Task PlayCurrentAsync()
    {
        var track = CurrentTrack;
        if (track is null) return;
        try
        {
            if (StreamResolver is null) throw ClientException.NotSupported("No stream resolver");
            var media = await StreamResolver(track);
            var source = media.Sources.FirstOrDefault()
                ?? throw ClientException.NotSupported("Empty streamable media");
            _player.Source = await CreateMediaSourceAsync(source.Url);
            _player.PlaybackRate = QueueSettingsSpeed;
            _player.Play();
            UpdateState();
        }
        catch (Exception ex)
        {
            ErrorOccurred?.Invoke(ex.Message);
        }
    }

    /// <summary>Playback volume 0.0–1.0 (MediaPlayer).</summary>
    public double Volume
    {
        get => _player.Volume;
        set => _player.Volume = Math.Clamp(value, 0.0, 1.0);
    }

    private double _speed = 1.0;
    public double QueueSettingsSpeed
    {
        get => _speed;
        set { _speed = value; _player.PlaybackRate = value; }
    }

    public void Play() { _player.Play(); UpdateState(); }
    public void Pause() { _player.Pause(); UpdateState(); }
    public void TogglePlayPause() { if (_isPlaying) Pause(); else Play(); }
    public void Seek(TimeSpan position) => _player.PlaybackSession.Position = position;

    public async Task NextAsync()
    {
        if (Queue.ShouldStopAtTrackEnd()) { Queue.CancelSleepTimer(); Pause(); return; }
        if (Queue.MoveNext()) await PlayCurrentAsync();
        else Pause();
    }

    public void Previous()
    {
        // Android behavior: restart track if >3s played, else previous.
        if (Position.TotalSeconds > 3) { Seek(TimeSpan.Zero); return; }
        if (Queue.MovePrevious()) _ = PlayCurrentAsync();
    }

    private void OnMediaEnded()
    {
        if (Queue.IsSleepTimerElapsed() || Queue.ShouldStopAtTrackEnd())
        {
            Queue.CancelSleepTimer();
            Pause();
            return;
        }
        _ = NextAsync();
    }

    private void UpdateState()
    {
        var playing = _player.PlaybackSession.PlaybackState == MediaPlaybackState.Playing;
        if (playing != _isPlaying)
        {
            _isPlaying = playing;
            PlayStateChanged?.Invoke(playing);
        }
        if (_smtc is not null)
            _smtc.PlaybackStatus = playing ? MediaPlaybackStatus.Playing : MediaPlaybackStatus.Paused;
        UpdateSmtcDisplay();
    }

    private void UpdateSmtcDisplay()
    {
        if (_smtc is null) return;
        var track = CurrentTrack;
        var updater = _smtc.DisplayUpdater;
        updater.Type = MediaPlaybackType.Music;
        updater.MusicProperties.Title = track?.Title ?? "Echo";
        updater.MusicProperties.Artist = track?.Artists.FirstOrDefault()?.Title ?? "";
        updater.MusicProperties.AlbumTitle = track?.Album?.Title ?? "";
        updater.Update();
        try
        {
            _smtc.PlaybackStatus = _isPlaying ? MediaPlaybackStatus.Playing : MediaPlaybackStatus.Paused;
        }
        catch { }
    }

    private static async Task<IMediaPlaybackSource> CreateMediaSourceAsync(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.IsFile)
        {
            var file = await StorageFile.GetFileFromPathAsync(uri.LocalPath);
            return MediaSource.CreateFromStorageFile(file);
        }
        if (File.Exists(url))
        {
            var file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(url));
            return MediaSource.CreateFromStorageFile(file);
        }
        return MediaSource.CreateFromUri(new Uri(url));
    }

    public void Dispose()
    {
        _player.Dispose();
    }
}
