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
