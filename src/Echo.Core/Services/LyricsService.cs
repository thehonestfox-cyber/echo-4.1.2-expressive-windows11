using System.Globalization;
using System.Text.RegularExpressions;
using Echo.Core.Models;

namespace Echo.Core.Services;

/// <summary>F09 — LRC parser (synced lyrics) + plain-text fallback.
/// Equivalent of LyricsViewModel's synced/simple handling.</summary>
public static partial class LyricsParser
{
    [GeneratedRegex(@"^\[(\d{1,3}):(\d{2})(?:[.:](\d{1,3}))?\]")]
    private static partial Regex TimestampRegex();

    public static Lyrics Parse(string text, string? extensionId = null)
    {
        var lines = new List<LyricsLine>();
        foreach (var raw in text.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0) continue;
            var m = TimestampRegex().Match(line);
            if (m.Success)
            {
                long min = long.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                long sec = long.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                long ms = 0;
                if (m.Groups[3].Success)
                {
                    var frac = m.Groups[3].Value;
                    ms = long.Parse(frac.Length switch { 1 => frac + "00", 2 => frac + "0", _ => frac },
                        CultureInfo.InvariantCulture);
                }
                var lyric = line[m.Length..].Trim();
                lines.Add(new LyricsLine(min * 60_000 + sec * 1000 + ms, lyric));
            }
            else if (!line.StartsWith('[')) // skip [ti:...]/[offset:] tags
            {
                lines.Add(new LyricsLine(null, line));
            }
        }
        lines.Sort((a, b) => (a.TimeMs ?? long.MaxValue).CompareTo(b.TimeMs ?? long.MaxValue));
        return new Lyrics(lines, extensionId);
    }

    /// <summary>Index of the active synced line for a playback position (binary search).</summary>
    public static int ActiveIndex(Lyrics lyrics, long positionMs)
    {
        int lo = 0, hi = lyrics.Lines.Count - 1, ans = -1;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            var t = lyrics.Lines[mid].TimeMs;
            if (t is null) return -1;
            if (t.Value <= positionMs) { ans = mid; lo = mid + 1; }
            else hi = mid - 1;
        }
        return ans;
    }
}
