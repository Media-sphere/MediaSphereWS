using MediaSphereCore.Enums;
using System.Text.Json.Serialization;

namespace MediaSphereWS.Models;

public class DownloadProgressInfo {
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public DownloadStatus Status { get; set; }
    public long TotalSize { get; set; }
    public long DownloadedSize { get; set; }
    public double Progress { get; set; } // 0 à 100
    public double Speed { get; set; } // Octets par seconde
    public TimeSpan? RemainingTime { get; set; }

    [JsonIgnore]
    public string? FormattedRemainingTime => RemainingTime switch {
        null => null,
        TimeSpan t when t.TotalDays >= 1 => $"{(int)t.TotalDays}d {t.Hours}h",
        TimeSpan t when t.TotalHours >= 1 => $"{(int)t.TotalHours}h {t.Minutes}m",
        TimeSpan t when t.TotalMinutes >= 1 => $"{t.Minutes}m {t.Seconds}s",
        TimeSpan t when t.TotalSeconds >= 0 => $"{Math.Max(1, (int)t.TotalSeconds)}s",
        _ => null
    };

    public string? ErrorMessage { get; set; }
    public string SourceName { get; set; } = string.Empty;
    public string? Image { get; set; }
    public MediaType MediaType { get; set; }
    public int? SeasonNumber { get; set; }
    public int? EpisodeNumber { get; set; }

    [JsonIgnore]
    public CancellationTokenSource? Cts { get; set; }

    [JsonIgnore]
    public Func<Task>? PauseAction { get; set; }

    [JsonIgnore]
    public Func<Task>? ResumeAction { get; set; }
}
