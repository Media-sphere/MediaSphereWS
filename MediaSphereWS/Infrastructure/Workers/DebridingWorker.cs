using MediaSphereCore.Links;
using MediaSphereCore.Media;
using MediaSphereCore.Plugins.Debriders;
using MediaSphereWS.Infrastructure.Messaging;
using MediaSphereWS.Interfaces.Services;
using MediaSphereWS.Models;

namespace MediaSphereWS.Infrastructure.Workers;

/// <summary>
/// Background service that processes the debriding queue from the DebridingChannel.
/// </summary>
[RegisterHostedService]
public class DebridingWorker(
    ILogger<DebridingWorker> logger,
    DebridingChannel debridingChannel,
    DownloadChannel downloadChannel,
    IDownloadTrackingService trackingService,
    IEnumerable<IDebriderPlugin> debriderPlugins) : BackgroundService {
   private readonly ILogger<DebridingWorker> _logger = logger;
   private readonly DebridingChannel _debridingChannel = debridingChannel;
   private readonly DownloadChannel _downloadChannel = downloadChannel;
   private readonly IDownloadTrackingService _trackingService = trackingService;
   private readonly IEnumerable<IDebriderPlugin> _debriderPlugins = debriderPlugins;

   protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
      _logger.LogInformation("Debriding worker is starting.");

      await foreach (DownloadRequest request in _debridingChannel.Reader.ReadAllAsync(stoppingToken).Select(item => item.Request).WithCancellation(stoppingToken)) {
         MediaBase? media = request.Media;
         if (media is null) {
            _logger.LogWarning("Debriding request with null media object.");
            continue;
         }

         DownloadProgressInfo? progress = _trackingService.GetDownload(request.TrackingId);
         if (progress is not null) {
            progress.Status = DownloadStatus.Debriding;
            _trackingService.AddOrUpdateDownload(progress);
         }

         CancellationToken ct = progress?.Cts?.Token ?? stoppingToken;

         if (ct.IsCancellationRequested) continue;

         _logger.LogInformation("Processing debriding request for {Title}", media.Title);

         try {
            // Trouver un débrideur qui peut gérer au moins un des liens du média
            IDebriderPlugin? debrider = _debriderPlugins.FirstOrDefault(p => media.Links.Any(p.CanDebride));
            if (debrider is null) {
               _logger.LogWarning("No debrider found for any links in {Title}", media.Title);
               if (progress != null) {
                  progress.Status = DownloadStatus.Error;
                  progress.ErrorMessage = "No debrider found";
                  _trackingService.AddOrUpdateDownload(progress);
               }
               continue;
            }

            if (!debrider.IsReady) {
               _logger.LogWarning("Debrider {Name} is not ready.", debrider.Name);
               continue;
            }

            MediaBase debridedMedia = await debrider.DebrideAsync(media, ct);
            ct.ThrowIfCancellationRequested();

            if (debridedMedia.Links.Count == 0 && progress is not null) {
               progress.Status = DownloadStatus.Error;
               progress.ErrorMessage = "All links are down";
               _trackingService.AddOrUpdateDownload(progress);
            }

            // Mettre en file d'attente chaque lien débridé
            foreach (MediaLink finalLink in debridedMedia.Links) {
               DownloadItem downloadItem = new DownloadItem(request.TrackingId, finalLink, request.TargetPath);
               await _downloadChannel.Writer.WriteAsync(downloadItem, stoppingToken);
               _logger.LogInformation("Successfully queued {Url} for download.", finalLink.Url);
            }

         } catch (OperationCanceledException) {
            _logger.LogWarning("Debriding worker is stopping.");
            break;
         } catch (Exception ex) {
            _logger.LogError(ex, "An error occurred during debriding of {Title}", media.Title);
            if (progress != null) {
               progress.Status = DownloadStatus.Error;
               progress.ErrorMessage = ex.Message;
               _trackingService.AddOrUpdateDownload(progress);
            }
         }
      }
   }
}
