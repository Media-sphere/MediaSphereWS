using DownloaderNET;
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
    ISettingsService settingsService) : BackgroundService {
   private readonly ILogger<DownloadWorker> _logger = logger;
   private readonly DownloadChannel _channel = channel;
   private readonly IDownloadTrackingService _trackingService = trackingService;
   private readonly ISettingsService _settingsService = settingsService;

   private int _activeDownloads = 0;
   private readonly object _concurrencyLock = new();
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

         // On clone les settings pour éviter que le downloader ne modifie les réglages globaux
         DownloaderSettings downloadSettings = FastCloner.FastCloner.DeepClone(_settingsService.Settings.Downloader)!;
         using Downloader downloader = new Downloader(item.Link.Url, filePath, downloadSettings);

         DownloadEtaEstimator etaEstimator = new();

         // On créé notre TCS pour attendre la fin du download
         var tcs = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

         downloader.OnProgress += (chunks, fileQueue) => {
            if (progressInfo != null && chunks.Count > 0) {
               double avgProgress = chunks.Average(m => m.Progress);
               progressInfo.Progress = Math.Round(avgProgress, 2);
               progressInfo.DownloadedSize = chunks.Sum(m => m.DownloadBytes);
               progressInfo.TotalSize = chunks.Sum(m => m.LengthBytes);
               double instantSpeed = chunks.Where(chunk => chunk.IsActive).Sum(m => m.Speed);

               var (smoothedSpeed, remainingTime) = etaEstimator.Update(instantSpeed, progressInfo.DownloadedSize, progressInfo.TotalSize);
               progressInfo.Speed = smoothedSpeed;
               progressInfo.RemainingTime = remainingTime;

               _trackingService.AddOrUpdateDownload(progressInfo);
            }
         };

         downloader.OnComplete += (contentSize, ex) => {
            if (progressInfo != null) {
               if (ex != null && ex is not OperationCanceledException) {
                  progressInfo.Status = DownloadStatus.Error;
                  progressInfo.ErrorMessage = ex.Message;
                  progressInfo.RemainingTime = null;
                  tcs.TrySetException(ex);
               } else if (ct.IsCancellationRequested || ex is OperationCanceledException) {
                  progressInfo.Status = DownloadStatus.Canceled;
                  progressInfo.RemainingTime = null;
                  tcs.TrySetCanceled(ct);
               } else {
                  progressInfo.Status = DownloadStatus.Completed;
                  progressInfo.Progress = 100;
                  progressInfo.TotalSize = contentSize;
                  progressInfo.DownloadedSize = contentSize;
                  progressInfo.Speed = 0;
                  progressInfo.RemainingTime = null;
                  tcs.TrySetResult(true);
               }
               _trackingService.AddOrUpdateDownload(progressInfo);
            } else {
               tcs.TrySetResult(true);
            }
            downloader.Dispose();
            return Task.CompletedTask;
         };

         await downloader.Download(ct);

         // On attend la fin réelle via l'event OnComplete
         await tcs.Task;

         _logger.LogInformation("Finished download of {Url}", item.Link.Url);
      } catch (OperationCanceledException) {
         _logger.LogWarning("Download of {Url} was canceled.", item.Link.Url);
         if (progressInfo != null) {
            progressInfo.Status = DownloadStatus.Canceled;
            progressInfo.Speed = 0;
            progressInfo.RemainingTime = null;
            _trackingService.AddOrUpdateDownload(progressInfo);
         }
         CleanupFile(filePath);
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
      } catch (Exception ex) {
         _logger.LogWarning(ex, "Failed to cleanup file: {Path}", filePath);
      }
   }

   private async Task<string?> GetFileNameFromServerAsync(string url, CancellationToken ct) {
      try {
         using HttpClient client = new HttpClient();

         HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Head, url);
         HttpResponseMessage response = await client.SendAsync(request, ct);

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
