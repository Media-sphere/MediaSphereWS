using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using Microsoft.Win32.SafeHandles;

namespace MediaSphereWS.Infrastructure.Downloading;

/// <summary>
/// High-performance, resumable, multi-connection HTTP file downloader with configurable RAM write caching,
/// pause/resume support (including across restarts), network outage recovery, and lifecycle events.
/// </summary>
public sealed class Downloader : IDisposable {
   private const int ReadChunkSize = 64 * 1024; // 64 KB (stays strictly on SOH, never hits LOH)

   private readonly string _url;
   private readonly string _destinationPath;
   private readonly DownloaderSettings _settings;
   private readonly string? _userAgent;
   private readonly HttpClient _httpClient;
   private readonly bool _ownsHttpClient;

   private readonly Lock _stateLock = new();
   private readonly Lock _resumeStateLock = new();
   private TaskCompletionSource _pauseTcs = CreateCompletedTcs();
   private volatile bool _isPaused;
   private volatile bool _disposed;

   private DownloadLifecycleState _state = DownloadLifecycleState.Idle;
   private DownloadResumeState? _resumeState;
   private DiskWriteCache? _cache;
   private long _downloadedBytes;
   private long _totalBytes;
   private int _activeConnections;
   private bool _resumeStateDirty;

   public DownloadLifecycleState State => _state;
   public long DownloadedBytes => Interlocked.Read(ref _downloadedBytes);
   public long TotalBytes => Interlocked.Read(ref _totalBytes);
   public long CachedBytesInRam => _cache?.CurrentCachedBytes ?? 0;

   public event Action<DownloadStartedEventArgs>? OnStarted;
   public event Action<DownloadProgressEventArgs>? OnProgressChanged;
   public event Action<DownloadStateChangedEventArgs>? OnPaused;
   public event Action<DownloadStateChangedEventArgs>? OnResumed;
   public event Action<DownloadRetryEventArgs>? OnRetrying;
   public event Action<DownloadCompletedEventArgs>? OnCompleted;
   public event Action<DownloadStateChangedEventArgs>? OnCanceled;
   public event Action<DownloadFailedEventArgs>? OnFailed;
   public event Action<DownloadLifecycleState>? OnStateChanged;

   public Downloader(
      string url,
      string destinationPath,
      DownloaderSettings? settings = null,
      HttpClient? httpClient = null,
      string? userAgent = null) {
      ArgumentException.ThrowIfNullOrWhiteSpace(url);
      ArgumentException.ThrowIfNullOrWhiteSpace(destinationPath);

      _url = url;
      _destinationPath = destinationPath;
      _settings = settings ?? new DownloaderSettings();
      _userAgent = userAgent;

      if (httpClient is not null) {
         _httpClient = httpClient;
         _ownsHttpClient = false;
      } else {
         var handler = new SocketsHttpHandler {
            AutomaticDecompression = DecompressionMethods.None,
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            MaxConnectionsPerServer = Math.Max(16, Math.Max(1, _settings.Parallel) * 2),
            ConnectTimeout = TimeSpan.FromMilliseconds(Math.Max(5000, _settings.Timeout))
         };
         _httpClient = new HttpClient(handler) {
            // Per-read timeouts are managed manually so large file transfers never hit HttpClient.Timeout
            Timeout = Timeout.InfiniteTimeSpan
         };
         _ownsHttpClient = true;
      }
   }

   /// <summary>
   /// Pauses an active download, flushes buffered RAM data to disk, saves resume metadata (if enabled), and frees RAM.
   /// </summary>
   public async Task PauseAsync() {
      bool shouldPause = false;
      lock (_stateLock) {
         if (_state is DownloadLifecycleState.Downloading or DownloadLifecycleState.Retrying) {
            _isPaused = true;
            _pauseTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            shouldPause = true;
         }
      }

      if (!shouldPause) return;

      SetState(DownloadLifecycleState.Paused);
      // Notifier immédiatement l'UI pour que la pause soit instantanée sans attendre le flush disque
      OnPaused?.Invoke(new DownloadStateChangedEventArgs(DownloadLifecycleState.Paused, DownloadedBytes, TotalBytes));

      // Flush disque uniquement si la reprise persistante est activée (FlushAsync libère déjà la RAM bloc par bloc)
      if (_settings.EnableResume && _cache is not null) {
         try {
            await _cache.FlushAsync(CancellationToken.None).ConfigureAwait(false);
            SaveResumeStateIfNeeded(force: true);
         } catch {
            // Best effort on pause
         }
      }
   }

   /// <summary>
   /// Resumes a paused download.
   /// </summary>
   public Task ResumeAsync() {
      bool shouldResume = false;
      TaskCompletionSource? tcsToRelease = null;

      lock (_stateLock) {
         if (_isPaused && _state == DownloadLifecycleState.Paused) {
            _isPaused = false;
            tcsToRelease = _pauseTcs;
            shouldResume = true;
         }
      }

      if (shouldResume) {
         SetState(DownloadLifecycleState.Downloading);
         tcsToRelease?.TrySetResult();
         OnResumed?.Invoke(new DownloadStateChangedEventArgs(DownloadLifecycleState.Downloading, DownloadedBytes, TotalBytes));
      }

      return Task.CompletedTask;
   }

   /// <summary>
   /// Starts or resumes the download and awaits its completion.
   /// </summary>
   public async Task DownloadAsync(CancellationToken ct = default) {
      ObjectDisposedException.ThrowIf(_disposed, this);

      Stopwatch sw = Stopwatch.StartNew();
      SetState(DownloadLifecycleState.Starting);

      string? dir = Path.GetDirectoryName(_destinationPath);
      if (!string.IsNullOrEmpty(dir)) {
         Directory.CreateDirectory(dir);
      }

      SafeFileHandle? fileHandle = null;
      using CancellationTokenSource progressCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
      Task? progressTask = null;

      try {
         // 1. Probe server capabilities (total size, range support, ETag/LastModified)
         ServerProbeResult probe = await ProbeServerWithRetryAsync(ct).ConfigureAwait(false);
         Interlocked.Exchange(ref _totalBytes, probe.TotalBytes);

         // 2. Plan chunks (resuming missing bytes if enabled, host supports ranges, and partial file exists)
         (DownloadResumeState resumeState, bool isResumedFromDisk, bool overwriteFile) = PrepareResumeState(probe);
         _resumeState = resumeState;

         long initialDownloaded = resumeState.Chunks.Sum(c => c.FlushedBytes);
         Interlocked.Exchange(ref _downloadedBytes, initialDownloaded);

         // If file is already 100% present on disk with exact size
         if (probe.TotalBytes > 0 && resumeState.Chunks.All(c => c.IsCompleted)) {
            DownloadResumeState.TryDelete(_destinationPath);
            SetState(DownloadLifecycleState.Completed);
            sw.Stop();
            OnStarted?.Invoke(new DownloadStartedEventArgs(_url, _destinationPath, probe.TotalBytes, probe.SupportsRanges, isResumedFromDisk, 0));
            OnProgressChanged?.Invoke(new DownloadProgressEventArgs(probe.TotalBytes, probe.TotalBytes, 100.0, 0, 0, 0));
            OnCompleted?.Invoke(new DownloadCompletedEventArgs(_destinationPath, probe.TotalBytes, sw.Elapsed));
            return;
         }

         if (overwriteFile) {
            DownloadResumeState.TryDelete(_destinationPath);
         }

         // 3. Open target file handle with concurrent async random access
         FileMode fileMode = overwriteFile ? FileMode.Create : FileMode.OpenOrCreate;
         long preallocSize = (overwriteFile && probe.TotalBytes > 0) ? probe.TotalBytes : 0;
         fileHandle = File.OpenHandle(
            _destinationPath,
            fileMode,
            FileAccess.Write,
            FileShare.Read,
            FileOptions.Asynchronous | FileOptions.RandomAccess,
            preallocationSize: preallocSize);

         // Save initial state file only when persistent resume is enabled
         if (_settings.EnableResume && resumeState.SupportsRanges && probe.TotalBytes > 0) {
            SaveResumeStateIfNeeded(force: true);
         }

         _cache = new DiskWriteCache(fileHandle, _settings.CacheSizeBytes, OnChunkFlushed);

         int activeChunkCount = resumeState.Chunks.Count(c => !c.IsCompleted);
         SetState(DownloadLifecycleState.Downloading);
         OnStarted?.Invoke(new DownloadStartedEventArgs(
            _url,
            _destinationPath,
            probe.TotalBytes,
            probe.SupportsRanges,
            isResumedFromDisk,
            activeChunkCount));

         // 4. Start periodic progress & checkpoint reporter
         progressTask = RunProgressLoopAsync(progressCts.Token);

         // 5. Download all incomplete chunks concurrently
         List<Task> chunkTasks = [];
         foreach (ChunkResumeState chunk in resumeState.Chunks) {
            if (chunk.IsCompleted) continue;
            chunkTasks.Add(DownloadChunkWithRetryAsync(chunk, resumeState.SupportsRanges, ct));
         }

         await Task.WhenAll(chunkTasks).ConfigureAwait(false);

         // 6. Flush remaining RAM cache to disk
         await _cache.FlushAsync(ct).ConfigureAwait(false);

         // Stop progress loop
         await progressCts.CancelAsync().ConfigureAwait(false);
         if (progressTask is not null) {
            try {
               await progressTask.ConfigureAwait(false);
            } catch (OperationCanceledException) {
               // Expected when stopping the background progress loop
            }
         }

         // Close file handle before finalizing
         fileHandle.Dispose();
         fileHandle = null;

         // Delete resume sidecar now that the file is complete
         DownloadResumeState.TryDelete(_destinationPath);

         long finalSize = probe.TotalBytes > 0 ? probe.TotalBytes : DownloadedBytes;
         Interlocked.Exchange(ref _totalBytes, finalSize);
         Interlocked.Exchange(ref _downloadedBytes, finalSize);

         // Free RAM cache immediately after download finishes
         _cache.Dispose();
         _cache = null;

         sw.Stop();
         SetState(DownloadLifecycleState.Completed);
         OnProgressChanged?.Invoke(new DownloadProgressEventArgs(finalSize, finalSize, 100.0, 0, 0, 0));
         OnCompleted?.Invoke(new DownloadCompletedEventArgs(_destinationPath, finalSize, sw.Elapsed));
      } catch (OperationCanceledException) {
         await StopProgressTaskAsync(progressCts, progressTask).ConfigureAwait(false);
         SaveResumeStateIfNeeded(force: true);
         ReleaseResources(fileHandle);
         SetState(DownloadLifecycleState.Canceled);
         OnCanceled?.Invoke(new DownloadStateChangedEventArgs(DownloadLifecycleState.Canceled, DownloadedBytes, TotalBytes));
         throw;
      } catch (Exception ex) {
         await StopProgressTaskAsync(progressCts, progressTask).ConfigureAwait(false);
         SaveResumeStateIfNeeded(force: true);
         ReleaseResources(fileHandle);
         SetState(DownloadLifecycleState.Failed);
         OnFailed?.Invoke(new DownloadFailedEventArgs(ex, DownloadedBytes));
         throw;
      }
   }

   private async Task DownloadChunkWithRetryAsync(ChunkResumeState chunk, bool supportsRanges, CancellationToken ct) {
      long currentOffset = chunk.NextOffset;
      int consecutiveAttempts = 0;
      DateTime? firstFailureUtc = null;
      int requestTimeoutMs = Math.Max(5000, _settings.Timeout);
      int retryTimeoutMs = Math.Max(500, _settings.RetryTimeout);
      int maxRetries = Math.Max(1, _settings.MaxRetries);

      while (true) {
         ct.ThrowIfCancellationRequested();
         await WaitIfPausedAsync(ct).ConfigureAwait(false);

         if (chunk.End >= 0 && currentOffset > chunk.End) {
            return;
         }

         Interlocked.Increment(ref _activeConnections);
         try {
            using HttpRequestMessage request = CreateRequest(HttpMethod.Get);
            if (supportsRanges && chunk.End >= 0) {
               request.Headers.Range = new RangeHeaderValue(currentOffset, chunk.End);
            }

            using CancellationTokenSource requestTimeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            requestTimeoutCts.CancelAfter(requestTimeoutMs);

            using HttpResponseMessage response = await _httpClient.SendAsync(
               request,
               HttpCompletionOption.ResponseHeadersRead,
               requestTimeoutCts.Token).ConfigureAwait(false);

            if (supportsRanges && chunk.End >= 0 && response.StatusCode == HttpStatusCode.OK && currentOffset > 0) {
               if (chunk.Index == 0) {
                  long rollback = currentOffset - chunk.Start;
                  if (rollback > 0) {
                     Interlocked.Add(ref _downloadedBytes, -rollback);
                  }
                  currentOffset = 0;
               } else {
                  throw new HttpRequestException($"Server ignored Range header for chunk {chunk.Index} (HTTP 200 instead of 206).");
               }
            } else {
               response.EnsureSuccessStatusCode();
            }

            await using Stream stream = await response.Content.ReadAsStreamAsync(requestTimeoutCts.Token).ConfigureAwait(false);
            byte[] readBuffer = GC.AllocateUninitializedArray<byte>(ReadChunkSize);

            while (true) {
               ct.ThrowIfCancellationRequested();
               await WaitIfPausedAsync(ct).ConfigureAwait(false);

               using CancellationTokenSource readTimeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
               readTimeoutCts.CancelAfter(requestTimeoutMs);

               int bytesRead = await stream.ReadAsync(readBuffer.AsMemory(0, readBuffer.Length), readTimeoutCts.Token).ConfigureAwait(false);
               if (bytesRead == 0) {
                  break;
               }

               int bytesToWrite = bytesRead;
               if (chunk.End >= 0) {
                  long remaining = chunk.End - currentOffset + 1;
                  if (remaining <= 0) break;
                  if (bytesToWrite > remaining) {
                     bytesToWrite = (int)remaining;
                  }
               }

               await _cache!.WriteAsync(chunk.Index, currentOffset, readBuffer.AsMemory(0, bytesToWrite), ct).ConfigureAwait(false);

               currentOffset += bytesToWrite;
               Interlocked.Add(ref _downloadedBytes, bytesToWrite);

               consecutiveAttempts = 0;
               firstFailureUtc = null;
               if (_state == DownloadLifecycleState.Retrying && !_isPaused) {
                  SetState(DownloadLifecycleState.Downloading);
               }

               if (chunk.End >= 0 && currentOffset > chunk.End) {
                  return;
               }
            }

            if (chunk.End < 0 || currentOffset > chunk.End) {
               return;
            }

            throw new IOException($"Premature end of stream on chunk {chunk.Index}: expected up to byte {chunk.End}, got {currentOffset - 1}.");
         } catch (OperationCanceledException) when (ct.IsCancellationRequested) {
            throw;
         } catch (Exception ex) when (IsTransientError(ex)) {
            if (!supportsRanges && currentOffset > 0) {
               Interlocked.Add(ref _downloadedBytes, -currentOffset);
               currentOffset = 0;
               _cache?.ClearMemory();
            }

            consecutiveAttempts++;
            firstFailureUtc ??= DateTime.UtcNow;
            TimeSpan elapsedSinceFailure = DateTime.UtcNow - firstFailureUtc.Value;

            if (consecutiveAttempts > maxRetries || elapsedSinceFailure.TotalMilliseconds >= retryTimeoutMs) {
               throw new TimeoutException(
                  $"Download failed after {consecutiveAttempts} attempts ({elapsedSinceFailure.TotalSeconds:F1}s) on chunk {chunk.Index}: {ex.Message}",
                  ex);
            }

            double backoffMs = Math.Min(15_000, 1000 * Math.Pow(2, Math.Min(consecutiveAttempts - 1, 4)));
            double remainingTimeoutMs = Math.Max(100, retryTimeoutMs - elapsedSinceFailure.TotalMilliseconds);
            TimeSpan delay = TimeSpan.FromMilliseconds(Math.Min(backoffMs, remainingTimeoutMs));

            if (!_isPaused) {
               SetState(DownloadLifecycleState.Retrying);
            }
            OnRetrying?.Invoke(new DownloadRetryEventArgs(chunk.Index, consecutiveAttempts, delay, ex));

            await Task.Delay(delay, ct).ConfigureAwait(false);
         } finally {
            Interlocked.Decrement(ref _activeConnections);
         }
      }
   }

   private async Task<ServerProbeResult> ProbeServerWithRetryAsync(CancellationToken ct) {
      int attempts = 0;
      DateTime? firstFailureUtc = null;
      int retryTimeoutMs = Math.Max(500, _settings.RetryTimeout);
      int maxRetries = Math.Max(1, _settings.MaxRetries);

      while (true) {
         ct.ThrowIfCancellationRequested();
         try {
            return await ProbeServerOnceAsync(ct).ConfigureAwait(false);
         } catch (OperationCanceledException) when (ct.IsCancellationRequested) {
            throw;
         } catch (Exception ex) when (IsTransientError(ex)) {
            attempts++;
            firstFailureUtc ??= DateTime.UtcNow;
            TimeSpan elapsed = DateTime.UtcNow - firstFailureUtc.Value;

            if (attempts > maxRetries || elapsed.TotalMilliseconds >= retryTimeoutMs) {
               throw new TimeoutException($"Unable to reach download server after {attempts} attempts: {ex.Message}", ex);
            }

            TimeSpan delay = TimeSpan.FromMilliseconds(Math.Min(10_000, 1000 * Math.Pow(2, Math.Min(attempts - 1, 3))));
            SetState(DownloadLifecycleState.Retrying);
            OnRetrying?.Invoke(new DownloadRetryEventArgs(-1, attempts, delay, ex));
            await Task.Delay(delay, ct).ConfigureAwait(false);
         }
      }
   }

   private async Task<ServerProbeResult> ProbeServerOnceAsync(CancellationToken ct) {
      long totalBytes = -1;
      bool supportsRanges = false;
      string? eTag = null;
      DateTimeOffset? lastModified = null;
      int requestTimeoutMs = Math.Max(5000, _settings.Timeout);

      using CancellationTokenSource timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
      timeoutCts.CancelAfter(requestTimeoutMs);

      try {
         using HttpRequestMessage headReq = CreateRequest(HttpMethod.Head);
         using HttpResponseMessage headResp = await _httpClient.SendAsync(
            headReq,
            HttpCompletionOption.ResponseHeadersRead,
            timeoutCts.Token).ConfigureAwait(false);

         if (headResp.IsSuccessStatusCode) {
            totalBytes = headResp.Content.Headers.ContentLength ?? -1;
            supportsRanges = headResp.Headers.AcceptRanges.Any(r => string.Equals(r, "bytes", StringComparison.OrdinalIgnoreCase));
            eTag = headResp.Headers.ETag?.Tag;
            lastModified = headResp.Content.Headers.LastModified;

            if (totalBytes > 0 && supportsRanges) {
               return new ServerProbeResult(totalBytes, supportsRanges, eTag, lastModified);
            }
         }
      } catch (HttpRequestException) {
         // Some servers reject HEAD; fall through to Range 0-0 GET probe
      }

      using CancellationTokenSource fallbackTimeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
      fallbackTimeoutCts.CancelAfter(requestTimeoutMs);

      using HttpRequestMessage rangeReq = CreateRequest(HttpMethod.Get);
      rangeReq.Headers.Range = new RangeHeaderValue(0, 0);

      using HttpResponseMessage rangeResp = await _httpClient.SendAsync(
         rangeReq,
         HttpCompletionOption.ResponseHeadersRead,
         fallbackTimeoutCts.Token).ConfigureAwait(false);

      rangeResp.EnsureSuccessStatusCode();

      eTag ??= rangeResp.Headers.ETag?.Tag;
      lastModified ??= rangeResp.Content.Headers.LastModified;

      if (rangeResp.StatusCode == HttpStatusCode.PartialContent) {
         supportsRanges = true;
         if (rangeResp.Content.Headers.ContentRange?.Length is long crLength) {
            totalBytes = crLength;
         }
      } else {
         supportsRanges = false;
         if (totalBytes <= 0 && rangeResp.Content.Headers.ContentLength is long clLength) {
            totalBytes = clLength;
         }
      }

      return new ServerProbeResult(totalBytes, supportsRanges, eTag, lastModified);
   }

   private (DownloadResumeState State, bool IsResumed, bool OverwriteFile) PrepareResumeState(ServerProbeResult probe) {
      bool fileExists = File.Exists(_destinationPath);
      long existingFileLength = fileExists ? new FileInfo(_destinationPath).Length : 0;

      if (_settings.EnableResume && probe.SupportsRanges && probe.TotalBytes > 0 && fileExists) {
         DownloadResumeState? saved = DownloadResumeState.TryLoad(_destinationPath);
         if (saved is not null &&
             saved.SupportsRanges &&
             saved.TotalBytes == probe.TotalBytes &&
             saved.Chunks.Count > 0 &&
             MetadataMatches(saved, probe)) {
            long maxFlushedEnd = saved.Chunks.Where(c => c.FlushedBytes > 0).Select(c => c.Start + c.FlushedBytes).DefaultIfEmpty(0).Max();
            if (existingFileLength >= maxFlushedEnd) {
               saved.Url = _url;
               bool hasProgress = saved.Chunks.Any(c => c.FlushedBytes > 0);
               return (saved, hasProgress, OverwriteFile: false);
            }
         }

         if (existingFileLength > 0 && existingFileLength <= probe.TotalBytes) {
            List<ChunkResumeState> chunks = [
               new ChunkResumeState {
                  Index = 0,
                  Start = 0,
                  End = existingFileLength - 1,
                  FlushedBytes = existingFileLength
               }
            ];

            if (existingFileLength < probe.TotalBytes) {
               long remainingStart = existingFileLength;
               long remainingLength = probe.TotalBytes - existingFileLength;
               chunks.AddRange(CreateChunks(remainingStart, remainingLength, startIndex: 1));
            }

            var resumedState = new DownloadResumeState {
               Url = _url,
               TotalBytes = probe.TotalBytes,
               ETag = probe.ETag,
               LastModified = probe.LastModified,
               SupportsRanges = true,
               Chunks = chunks
            };
            return (resumedState, IsResumed: true, OverwriteFile: false);
         }
      }

      List<ChunkResumeState> freshChunks;
      if (probe.SupportsRanges && probe.TotalBytes > 0) {
         freshChunks = CreateChunks(0, probe.TotalBytes, startIndex: 0);
      } else {
         freshChunks = [
            new ChunkResumeState {
               Index = 0,
               Start = 0,
               End = probe.TotalBytes > 0 ? probe.TotalBytes - 1 : -1,
               FlushedBytes = 0
            }
         ];
      }

      var freshState = new DownloadResumeState {
         Url = _url,
         TotalBytes = probe.TotalBytes,
         ETag = probe.ETag,
         LastModified = probe.LastModified,
         SupportsRanges = probe.SupportsRanges,
         Chunks = freshChunks
      };
      return (freshState, IsResumed: false, OverwriteFile: true);
   }

   private List<ChunkResumeState> CreateChunks(long startOffset, long length, int startIndex) {
      int connections = Math.Max(1, _settings.Parallel);
      if (length < _settings.MinMultiConnectionSizeBytes || connections == 1) {
         return [
            new ChunkResumeState {
               Index = startIndex,
               Start = startOffset,
               End = startOffset + length - 1,
               FlushedBytes = 0
            }
         ];
      }

      int actualConnections = (int)Math.Min(connections, Math.Max(1, length / (256 * 1024)));
      long baseChunkSize = length / actualConnections;
      long remainder = length % actualConnections;

      List<ChunkResumeState> chunks = new(actualConnections);
      long current = startOffset;
      for (int i = 0; i < actualConnections; i++) {
         long size = baseChunkSize + (i < remainder ? 1 : 0);
         chunks.Add(new ChunkResumeState {
            Index = startIndex + i,
            Start = current,
            End = current + size - 1,
            FlushedBytes = 0
         });
         current += size;
      }

      return chunks;
   }

   private static bool MetadataMatches(DownloadResumeState saved, ServerProbeResult probe) {
      if (!string.IsNullOrEmpty(saved.ETag) && !string.IsNullOrEmpty(probe.ETag)) {
         return string.Equals(saved.ETag, probe.ETag, StringComparison.Ordinal);
      }
      if (saved.LastModified.HasValue && probe.LastModified.HasValue) {
         return saved.LastModified.Value == probe.LastModified.Value;
      }
      return true;
   }

   private void OnChunkFlushed(int chunkIndex, long endOffsetExclusive) {
      if (_resumeState is null) return;
      lock (_resumeStateLock) {
         ChunkResumeState? chunk = _resumeState.Chunks.FirstOrDefault(c => c.Index == chunkIndex);
         if (chunk is not null) {
            long flushed = endOffsetExclusive - chunk.Start;
            if (flushed > chunk.FlushedBytes) {
               chunk.FlushedBytes = flushed;
               _resumeStateDirty = true;
            }
         }
      }
   }

   private void SaveResumeStateIfNeeded(bool force) {
      if (!_settings.EnableResume || _resumeState is null || !_resumeState.SupportsRanges || _resumeState.TotalBytes <= 0) return;
      lock (_resumeStateLock) {
         if (!force && !_resumeStateDirty) return;
         try {
            _resumeState.Save(_destinationPath);
            _resumeStateDirty = false;
         } catch {
            // Best effort checkpoint
         }
      }
   }

   private async Task RunProgressLoopAsync(CancellationToken ct) {
      int intervalMs = Math.Max(100, _settings.UpdateTime);
      long lastDownloaded = DownloadedBytes;
      Stopwatch tickSw = Stopwatch.StartNew();
      Stopwatch checkpointSw = Stopwatch.StartNew();

      try {
         while (!ct.IsCancellationRequested) {
            await Task.Delay(intervalMs, ct).ConfigureAwait(false);

            long currentDownloaded = DownloadedBytes;
            long total = TotalBytes;
            double elapsedSec = Math.Max(0.001, tickSw.Elapsed.TotalSeconds);
            double speed = Math.Max(0, (currentDownloaded - lastDownloaded) / elapsedSec);
            double progress = total > 0 ? Math.Clamp((double)currentDownloaded / total * 100.0, 0.0, 100.0) : 0.0;

            lastDownloaded = currentDownloaded;
            tickSw.Restart();

            OnProgressChanged?.Invoke(new DownloadProgressEventArgs(
               currentDownloaded,
               total,
               Math.Round(progress, 2),
               speed,
               Volatile.Read(ref _activeConnections),
               CachedBytesInRam));

            if (checkpointSw.ElapsedMilliseconds >= 2000) {
               SaveResumeStateIfNeeded(force: false);
               checkpointSw.Restart();
            }
         }
      } catch (OperationCanceledException) {
         // Normal exit
      }
   }

   private async Task WaitIfPausedAsync(CancellationToken ct) {
      if (!_isPaused) return;
      Task waitTask;
      lock (_stateLock) {
         waitTask = _pauseTcs.Task;
      }
      await waitTask.WaitAsync(ct).ConfigureAwait(false);
   }

   private static async Task StopProgressTaskAsync(CancellationTokenSource progressCts, Task? progressTask) {
      try {
         await progressCts.CancelAsync().ConfigureAwait(false);
         if (progressTask is not null) {
            await progressTask.ConfigureAwait(false);
         }
      } catch {
         // Ignore cancellation errors
      }
   }

   private void ReleaseResources(SafeFileHandle? fileHandle) {
      try {
         _cache?.Dispose();
      } catch {
         // Best-effort cleanup on cancellation or error
      }
      _cache = null;
      try {
         fileHandle?.Dispose();
      } catch {
         // Best-effort cleanup on cancellation or error
      }
   }

   private void SetState(DownloadLifecycleState newState) {
      bool changed;
      lock (_stateLock) {
         changed = _state != newState;
         _state = newState;
      }
      if (changed) {
         OnStateChanged?.Invoke(newState);
      }
   }

   private HttpRequestMessage CreateRequest(HttpMethod method) {
      HttpRequestMessage request = new(method, _url);
      if (!string.IsNullOrWhiteSpace(_userAgent)) {
         request.Headers.UserAgent.ParseAdd(_userAgent);
      }
      return request;
   }

   private static bool IsTransientError(Exception ex) =>
      ex is HttpRequestException or IOException or TimeoutException or TaskCanceledException;

   private static TaskCompletionSource CreateCompletedTcs() {
      var tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
      tcs.SetResult();
      return tcs;
   }

   public void Dispose() {
      if (_disposed) return;
      _disposed = true;

      _cache?.Dispose();
      _cache = null;

      if (_ownsHttpClient) {
         _httpClient.Dispose();
      }
   }

   private sealed record ServerProbeResult(
      long TotalBytes,
      bool SupportsRanges,
      string? ETag,
      DateTimeOffset? LastModified);
}
