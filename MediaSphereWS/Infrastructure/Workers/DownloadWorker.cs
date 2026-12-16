using MediaSphereWS.Infrastructure.Downloading;
using MediaSphereWS.Infrastructure.Messaging;
using MediaSphereWS.Interfaces.Services;
using MediaSphereWS.Models;
using MediaSphereWS.Helpers;

namespace MediaSphereWS.Infrastructure.Workers;

/// <summary>
/// Background service that processes the download queue from the DownloadChannel.
/// </summary>
[RegisterHostedService]
public class DownloadWorker(
    ILogger<DownloadWorker> logger,
    DownloadChannel channel,
    IDownloadTrackingService trackingService,
    ISettingsService settingsService,
    IHttpClientFactory httpClientFactory) : BackgroundService {
   private readonly ILogger<DownloadWorker> _logger = logger;
   private readonly DownloadChannel _channel = channel;
   private readonly IDownloadTrackingService _trackingService = trackingService;
   private readonly ISettingsService _settingsService = settingsService;
   private readonly IHttpClientFactory _httpClientFactory = httpClientFactory;

   private int _activeDownloads = 0;
   private readonly Lock _concurrencyLock = new();
   private readonly Queue<TaskCompletionSource<bool>> _waitingQueue = new();

   protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
      _logger.LogInformation("Download worker is starting.");
      await foreach (var item in _channel.Reader.ReadAllAsync(stoppingToken)) {
         _ = Task.Run(() => ProcessDownloadAsync(item, stoppingToken), stoppingToken);
      }
   }

   private async Task AcquireDownloadSlotAsync(CancellationToken ct) {
      TaskCompletionSource<bool>? tcs = null;
      lock (_concurrencyLock) {
         int max = Math.Max(1, _settingsService.Settings.Downloader.MaxConcurrentDownloads);
         if (_activeDownloads < max) {
            _activeDownloads++;
            return;
         }
         tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
         _waitingQueue.Enqueue(tcs);
      }

      using var reg = ct.Register(() => {
         lock (_concurrencyLock) {
            tcs.TrySetCanceled(ct);
         }
      });

      await tcs.Task;
   }

   private void ReleaseDownloadSlot() {
      lock (_concurrencyLock) {
         _activeDownloads = Math.Max(0, _activeDownloads - 1);
         int max = Math.Max(1, _settingsService.Settings.Downloader.MaxConcurrentDownloads);
         while (_activeDownloads < max && _waitingQueue.Count > 0) {
            var next = _waitingQueue.Dequeue();
            if (!next.Task.IsCompleted) {
               _activeDownloads++;
               next.TrySetResult(true);
               break;
            }
         }
      }
   }

   private async Task ProcessDownloadAsync(DownloadItem item, CancellationToken stoppingToken) {
      DownloadProgressInfo? progressInfo = _trackingService.GetDownload(item.Id);
      if (progressInfo is not null) {
         progressInfo.Status = DownloadStatus.Queued;
         // On lie le CTS du download au stoppingToken du worker
         if (progressInfo.Cts is not null) {
            var oldCts = progressInfo.Cts;
            progressInfo.Cts = CancellationTokenSource.CreateLinkedTokenSource(oldCts.Token, stoppingToken);
         } else {
            progressInfo.Cts = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
         }
         _trackingService.AddOrUpdateDownload(progressInfo);
      }

      CancellationToken ct = progressInfo?.Cts?.Token ?? stoppingToken;
      string? filePath = null;
      bool slotAcquired = false;

      try {
         await AcquireDownloadSlotAsync(ct);
         slotAcquired = true;

         _logger.LogInformation("Starting download of {Url} to {Path}", item.Link.Url, item.TargetPath);

         if (progressInfo is not null) {
            progressInfo.Status = DownloadStatus.Downloading;
            _trackingService.AddOrUpdateDownload(progressInfo);
         }

         string? fileName = await GetFileNameFromServerAsync(item.Link.Url, ct);

         if (string.IsNullOrEmpty(fileName)) {
            if (progressInfo is not null) {
               progressInfo.Status = DownloadStatus.Error;
               progressInfo.ErrorMessage = "Could not retrieve filename from server headers or URL.";
               progressInfo.RemainingTime = null;
               _trackingService.AddOrUpdateDownload(progressInfo);
            }
            return;
         }

         filePath = Path.Combine(item.TargetPath, fileName);

         // Snapshot settings so mid-download UI changes don't affect active transfers
         DownloaderSettings downloadSettings = FastCloner.FastCloner.DeepClone(_settingsService.Settings.Downloader)!;
         HttpClient downloaderHttpClient = _httpClientFactory.CreateClient("Downloader");
         using Downloader downloader = new(item.Link.Url, filePath, downloadSettings, downloaderHttpClient, _settingsService.Settings.UserAgent);
         DownloadEtaEstimator etaEstimator = new();

         downloader.OnStarted += args => {
            _logger.LogInformation(
               "Download started: {Path} ({TotalBytes} bytes, Ranges={SupportsRanges}, Resumed={Resumed}, Connections={Connections})",
               args.DestinationPath, args.TotalBytes, args.SupportsRangeResume, args.IsResumedFromDisk, args.ConnectionCount);
         };

         downloader.OnProgressChanged += args => {
            if (progressInfo is not null) {
               progressInfo.Progress = args.Progress;
               progressInfo.DownloadedSize = args.DownloadedBytes;
               progressInfo.TotalSize = args.TotalBytes;

               var (smoothedSpeed, remainingTime) = etaEstimator.Update(args.SpeedBytesPerSecond, args.DownloadedBytes, args.TotalBytes);
               progressInfo.Speed = smoothedSpeed;
               progressInfo.RemainingTime = remainingTime;

               _trackingService.AddOrUpdateDownload(progressInfo);
            }
         };

         downloader.OnRetrying += args => {
            _logger.LogWarning(
               "Transient error on chunk {ChunkIndex} for {Url} (attempt {Attempt}, retrying in {Delay}s): {Error}",
               args.ChunkIndex, item.Link.Url, args.Attempt, args.Delay.TotalSeconds, args.Error.Message);
         };

         downloader.OnCompleted += args => {
            if (progressInfo is not null) {
               progressInfo.Status = DownloadStatus.Completed;
               progressInfo.Progress = 100;
               progressInfo.TotalSize = args.TotalBytes;
               progressInfo.DownloadedSize = args.TotalBytes;
               progressInfo.Speed = 0;
               progressInfo.RemainingTime = null;
               _trackingService.AddOrUpdateDownload(progressInfo);
            }
         };

         await downloader.DownloadAsync(ct);

         _logger.LogInformation("Finished download of {Url}", item.Link.Url);
      } catch (OperationCanceledException) {
         _logger.LogWarning("Download of {Url} was canceled.", item.Link.Url);
         if (progressInfo != null) {
            progressInfo.Status = DownloadStatus.Canceled;
            progressInfo.Speed = 0;
            progressInfo.RemainingTime = null;
            _trackingService.AddOrUpdateDownload(progressInfo);
         }
         // Conserver le fichier partiel + .msdl uniquement si la reprise est activée et qu'il s'agit d'un arrêt serveur
         if (!(_settingsService.Settings.Downloader.EnableResume && stoppingToken.IsCancellationRequested)) {
            CleanupFile(filePath);
         }
      } catch (Exception ex) {
         _logger.LogError(ex, "An error occurred during download of {Url}", item.Link.Url);
         if (progressInfo != null) {
            progressInfo.Status = DownloadStatus.Error;
            progressInfo.ErrorMessage = ex.Message;
            progressInfo.Speed = 0;
            progressInfo.RemainingTime = null;
            _trackingService.AddOrUpdateDownload(progressInfo);
         }
         CleanupFile(filePath);
      } finally {
         if (slotAcquired) {
            ReleaseDownloadSlot();
         }
      }
   }

   private void CleanupFile(string? filePath) {
      try {
         if (!string.IsNullOrEmpty(filePath) && File.Exists(filePath)) {
            File.Delete(filePath);
            _logger.LogInformation("Cleaned up file: {Path}", filePath);
         }
         if (!string.IsNullOrEmpty(filePath)) {
            DownloadResumeState.TryDelete(filePath);
         }
      } catch (Exception ex) {
         _logger.LogWarning(ex, "Failed to cleanup file: {Path}", filePath);
      }
   }

   private async Task<string?> GetFileNameFromServerAsync(string url, CancellationToken ct) {
      try {
         HttpClient client = _httpClientFactory.CreateClient();

         using HttpRequestMessage request = new(HttpMethod.Head, url);
         using HttpResponseMessage response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);

         if (response.Content.Headers.ContentDisposition?.FileName is not null) {
            return response.Content.Headers.ContentDisposition.FileName.Trim('"');
         }

         if (response.Content.Headers.ContentDisposition?.FileNameStar is not null) {
            return response.Content.Headers.ContentDisposition.FileNameStar.Trim('"');
         }
      } catch (Exception ex) {
         _logger.LogWarning(ex, "Could not get filename from server headers for {Url}", url);
      }

      // Si pas de header, on prend la dernière partie de l'URL
      try {
         string fileName = Path.GetFileName(new Uri(url).LocalPath);
         return string.IsNullOrWhiteSpace(fileName) ? null : fileName;
      } catch {
         return null;
      }
   }
}
