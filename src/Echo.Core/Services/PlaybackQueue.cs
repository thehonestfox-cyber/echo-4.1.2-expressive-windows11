using CommunityToolkit.Mvvm.ComponentModel;
using Echo.Core.Models;

namespace Echo.Core.Services;

public enum RepeatMode { Off, All, One }

/// <summary>
/// F06-F08, F10, F24 — pure queue logic mirror of ShufflePlayer + PlayerViewModel
/// queue handling (shuffle order, repeat, sleep timer). UI/player bind to this;
/// no Android Media3 dependency. Unit-tested in Echo.Core.Tests.
/// </summary>
public sealed partial class PlaybackQueue : ObservableObject
{
    private readonly List<Track> _queue = new();
    private List<int> _shuffleOrder = new();
    private readonly Random _random = new();

    [ObservableProperty] private int _currentIndex = -1;
    [ObservableProperty] private bool _shuffle;
    [ObservableProperty] private RepeatMode _repeat = RepeatMode.Off;
    [ObservableProperty] private long? _sleepTimerEndMs;
    [ObservableProperty] private bool _sleepAtTrackEnd;

    public IReadOnlyList<Track> Queue => _queue;
    public Track? Current => CurrentIndex >= 0 && CurrentIndex < _queue.Count ? _queue[CurrentIndex] : null;
    public bool HasNext => Current is not null && (NextIndex() is not null);
    public event Action<Track?>? CurrentChanged;
    /// <summary>Raised on any queue mutation (used to persist queue.json, F06 keep-queue parity).</summary>
    public event Action? QueueChanged;

    public PlaybackQueue()
    {
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CurrentIndex)) CurrentChanged?.Invoke(Current);
            else if (e.PropertyName == nameof(Shuffle)) { RebuildShuffle(); QueueChanged?.Invoke(); }
            else if (e.PropertyName == nameof(Repeat)) QueueChanged?.Invoke();
        };
    }


    public void SetQueue(IReadOnlyList<Track> tracks, int startIndex = 0)
    {
        _queue.Clear();
        _queue.AddRange(tracks);
        CurrentIndex = tracks.Count == 0 ? -1 : Math.Clamp(startIndex, 0, tracks.Count - 1);
        RebuildShuffle(); // after CurrentIndex so shuffle pins the current track first
        QueueChanged?.Invoke();
    }

    public void Add(Track track, bool playNext = false)
    {
        if (playNext && CurrentIndex >= 0)
        {
            _queue.Insert(CurrentIndex + 1, track);
            RebuildShuffle();
        }
        else
        {
            _queue.Add(track);
            if (_queue.Count == 1) CurrentIndex = 0;
            RebuildShuffle();
        }
    }

    public void RemoveAt(int index)
    {
        if (index < 0 || index >= _queue.Count) return;
        _queue.RemoveAt(index);
        if (_queue.Count == 0) { CurrentIndex = -1; return; }
        if (index < CurrentIndex) CurrentIndex--;
        else if (index == CurrentIndex) CurrentIndex = Math.Min(index, _queue.Count - 1);
        RebuildShuffle();
    }

    public void Move(int from, int to)
    {
        if (from < 0 || to < 0 || from >= _queue.Count || to >= _queue.Count || from == to) return;
        var item = _queue[from];
        _queue.RemoveAt(from);
        _queue.Insert(to, item);
        if (CurrentIndex == from) CurrentIndex = to;
        else if (from < CurrentIndex && to >= CurrentIndex) CurrentIndex--;
        else if (from > CurrentIndex && to <= CurrentIndex) CurrentIndex++;
        RebuildShuffle();
    }

    public void Clear() { _queue.Clear(); _shuffleOrder.Clear(); CurrentIndex = -1; QueueChanged?.Invoke(); }

    public int? NextIndex()
    {
        if (_queue.Count == 0 || CurrentIndex < 0) return null;
        if (Repeat == RepeatMode.One) return CurrentIndex;
        if (Shuffle && _shuffleOrder.Count == _queue.Count)
        {
            int pos = _shuffleOrder.IndexOf(CurrentIndex);
            if (pos + 1 < _shuffleOrder.Count) return _shuffleOrder[pos + 1];
            return Repeat == RepeatMode.All ? _shuffleOrder[0] : null;
        }
        if (CurrentIndex + 1 < _queue.Count) return CurrentIndex + 1;
        return Repeat == RepeatMode.All ? 0 : null;
    }

    public int? PreviousIndex()
    {
        if (_queue.Count == 0 || CurrentIndex < 0) return null;
        if (Shuffle && _shuffleOrder.Count == _queue.Count)
        {
            int pos = _shuffleOrder.IndexOf(CurrentIndex);
            if (pos > 0) return _shuffleOrder[pos - 1];
            return Repeat == RepeatMode.All ? _shuffleOrder[^1] : null;
        }
        if (CurrentIndex > 0) return CurrentIndex - 1;
        return Repeat == RepeatMode.All ? _queue.Count - 1 : null;
    }

    public bool MoveNext() { var n = NextIndex(); if (n is null) return false; CurrentIndex = n.Value; return true; }
    public bool MovePrevious() { var p = PreviousIndex(); if (p is null) return false; CurrentIndex = p.Value; return true; }
    public void JumpTo(int index) { if (index >= 0 && index < _queue.Count) CurrentIndex = index; }

    // (Shuffle/Repeat/CurrentIndex side-effects are wired in the constructor
    // via PropertyChanged — see below.)

    private void RebuildShuffle()
    {
        QueueChanged?.Invoke();
        _shuffleOrder = Enumerable.Range(0, _queue.Count).ToList();
        if (!Shuffle || _queue.Count < 2) return;
        // Fisher-Yates, keeping current track first (ShufflePlayer behavior).
        for (int i = _shuffleOrder.Count - 1; i > 0; i--)
        {
            int j = _random.Next(i + 1);
            (_shuffleOrder[i], _shuffleOrder[j]) = (_shuffleOrder[j], _shuffleOrder[i]);
        }
        if (CurrentIndex >= 0)
        {
            _shuffleOrder.Remove(CurrentIndex);
            _shuffleOrder.Insert(0, CurrentIndex);
        }
    }

    // --- Sleep timer (F10): 15/30/45/60 min or end-of-track, like SleepTimerBottomSheet ---
    public void StartSleepTimer(TimeSpan duration) => SleepTimerEndMs = Environment.TickCount64 + (long)duration.TotalMilliseconds;
    public void StartSleepAtTrackEnd() => _sleepAtTrackEnd = true;
    public bool SleepTimerActive => SleepTimerEndMs is not null || _sleepAtTrackEnd;
    public bool IsSleepTimerElapsed() => SleepTimerEndMs is { } end && Environment.TickCount64 >= end;
    public bool ShouldStopAtTrackEnd() => _sleepAtTrackEnd;
    public void CancelSleepTimer() { SleepTimerEndMs = null; _sleepAtTrackEnd = false; }
}
