namespace MediaSphereWS.Infrastructure.Downloading;

public enum DownloadLifecycleState {
   Idle,
   Starting,
   Downloading,
   Paused,
   Retrying,
   Completed,
   Canceled,
   Failed
}

public sealed record DownloadStartedEventArgs(
   string Url,
   string DestinationPath,
   long TotalBytes,
   bool SupportsRangeResume,
   bool IsResumedFromDisk,
   int ConnectionCount);

public sealed record DownloadProgressEventArgs(
   long DownloadedBytes,
   long TotalBytes,
   double Progress,
   double SpeedBytesPerSecond,
   int ActiveConnections,
   long CachedBytesInRam);

public sealed record DownloadRetryEventArgs(
   int ChunkIndex,
   int Attempt,
   TimeSpan Delay,
   Exception Error);

public sealed record DownloadCompletedEventArgs(
   string FilePath,
   long TotalBytes,
   TimeSpan Elapsed);

public sealed record DownloadFailedEventArgs(
   Exception Exception,
   long DownloadedBytes);

public sealed record DownloadStateChangedEventArgs(
   DownloadLifecycleState State,
   long DownloadedBytes,
   long TotalBytes);
