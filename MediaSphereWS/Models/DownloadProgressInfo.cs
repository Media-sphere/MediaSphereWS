using MediaSphereCore.Enums;
using System.Text.Json.Serialization;

namespace MediaSphereWS.Models;

public enum DownloadStatus {
    Queued,
    Debriding,
    Downloading,
    Paused,
    Completed,
    Error,
    Canceled
}

public class DownloadProgressInfo {
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public DownloadStatus Status { get; set; }
    public long TotalSize { get; set; }
    public long DownloadedSize { get; set; }
    public double Progress { get; set; } // 0 à 100
    public double Speed { get; set; } // Octets par seconde
    public string? ErrorMessage { get; set; }
    public string SourceName { get; set; } = string.Empty;
    public string? Image { get; set; }
    public MediaType MediaType { get; set; }

    [JsonIgnore]
    public CancellationTokenSource? Cts { get; set; }
}
