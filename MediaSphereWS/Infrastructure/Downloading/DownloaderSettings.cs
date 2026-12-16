using System.Text.Json.Serialization;

namespace MediaSphereWS.Infrastructure.Downloading;

public sealed class DownloaderSettings {
   /// <summary>
   /// Maximum number of downloads running simultaneously.
   /// </summary>
   public int MaxConcurrentDownloads { get; set; } = 10;

   /// <summary>
   /// Number of parallel HTTP connections used per file when the server supports byte ranges.
   /// </summary>
   public int Parallel { get; set; } = 8;

   /// <summary>
   /// RAM cache size in GB allocated per download before flushing sequentially to disk.
   /// Set to 0 to disable RAM caching and write directly to disk (recommended for SSDs).
   /// </summary>
   public double CacheSizeGb { get; set; } = 0;

   /// <summary>
   /// Progress reporting interval in milliseconds.
   /// </summary>
   public int UpdateTime { get; set; } = 1000;

   /// <summary>
   /// Per-request / read inactivity timeout in milliseconds.
   /// </summary>
   public int Timeout { get; set; } = 30_000;

   /// <summary>
   /// Maximum total time in milliseconds to keep retrying after a network interruption before failing.
   /// </summary>
   public int RetryTimeout { get; set; } = 120_000;

   /// <summary>
   /// Maximum consecutive retry attempts per chunk during a network outage.
   /// </summary>
   public int MaxRetries { get; set; } = 15;

   /// <summary>
   /// Enables persistent resume support using a sidecar state file (.msdl) and existing partial files.
   /// Disabled by default.
   /// </summary>
   public bool EnableResume { get; set; } = false;

   private long? _cacheSizeBytesOverride;

   /// <summary>
   /// Effective RAM cache size in bytes (computed from <see cref="CacheSizeGb"/> unless overridden programmatically).
   /// </summary>
   [JsonIgnore]
   public long CacheSizeBytes {
      get => _cacheSizeBytesOverride ?? (long)(Math.Max(0, CacheSizeGb) * 1024L * 1024L * 1024L);
      set => _cacheSizeBytesOverride = Math.Max(0, value);
   }

   /// <summary>
   /// Minimum file size in bytes required to split into multiple parallel connections.
   /// </summary>
   [JsonIgnore]
   public long MinMultiConnectionSizeBytes { get; set; } = 1024 * 1024; // 1 MB
}
