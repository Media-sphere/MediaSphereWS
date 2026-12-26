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

      await foreach (DebridRequest request in _debridingChannel.Reader.ReadAllAsync(stoppingToken).WithCancellation(stoppingToken)) {
         MediaBase? media = request.Media;
         if (media is null) {
            _logger.LogWarning("Debriding request with null media object.");
            continue;
         }

         DownloadProgressInfo? progress = _trackingService.GetDownload(request.TrackingId);
         CancellationToken itemToken = progress?.Cts?.Token ?? CancellationToken.None;

         if (itemToken.IsCancellationRequested) {
            _logger.LogInformation("Debriding canceled for {Title}.", media.Title);
            _trackingService.Cancel(request.TrackingId);
            continue;
         }

         if (progress is not null) {
            progress.Status = DownloadStatus.Debriding;
            _trackingService.AddOrUpdateDownload(progress);
         }

         using CancellationTokenSource linkedCts = CancellationTokenSource.CreateLinkedTokenSource(itemToken, stoppingToken);
         CancellationToken ct = linkedCts.Token;

         _logger.LogInformation("Processing debriding request for {Title}", media.Title);

         try {
            // Trouver un débrideur prêt qui peut gérer au moins un des liens
            IDebriderPlugin? debrider = _debriderPlugins.FirstOrDefault(p => p.IsReady && media.Links.Any(p.CanDebride));
            if (debrider is null) {
               _logger.LogWarning("No ready debrider found for any links in {Title}", media.Title);
               _trackingService.Fail(request.TrackingId, "No debrider found");
               continue;
            }

            MediaBase debridedMedia = await debrider.DebrideAsync(media, ct);
            ct.ThrowIfCancellationRequested();

            if (debridedMedia.Links.Count == 0) {
               _trackingService.Fail(request.TrackingId, "All links are down");
            }

            // Mettre en file d'attente chaque lien débridé
            foreach (MediaLink finalLink in debridedMedia.Links) {
               ct.ThrowIfCancellationRequested();
               DownloadRequest downloadRequest = new DownloadRequest(request.TrackingId, finalLink, request.TargetPath, request.CustomFileName);
               await _downloadChannel.Writer.WriteAsync(downloadRequest, stoppingToken);
               _logger.LogInformation("Successfully queued {Url} for download.", finalLink.Url);
            }

         } catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) {
            _logger.LogWarning("Debriding worker is stopping.");
            break;
         } catch (OperationCanceledException) {
            _logger.LogInformation("Debriding canceled for {Title}.", media.Title);
            _trackingService.Cancel(request.TrackingId);
         } catch (Exception ex) {
            _logger.LogError(ex, "An error occurred during debriding of {Title}", media.Title);
            _trackingService.Fail(request.TrackingId, ex.Message);
         }
      }
   }
}
