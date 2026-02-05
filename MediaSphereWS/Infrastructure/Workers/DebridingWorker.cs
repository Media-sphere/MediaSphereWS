using MediaSphereCore.Links;
using MediaSphereCore.Media;
using MediaSphereCore.Plugins.Debriders;
using MediaSphereWS.Infrastructure.Messaging;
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
    IEnumerable<IDebriderPlugin> debriderPlugins) : BackgroundService {
   private readonly ILogger<DebridingWorker> _logger = logger;
   private readonly DebridingChannel _debridingChannel = debridingChannel;
   private readonly DownloadChannel _downloadChannel = downloadChannel;
   private readonly IEnumerable<IDebriderPlugin> _debriderPlugins = debriderPlugins;

   protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
      _logger.LogInformation("Debriding worker is starting.");

      await foreach (DownloadRequest request in _debridingChannel.Reader.ReadAllAsync(stoppingToken).Select(item => item.Request)) {
         MediaBase? media = request.Media;
         if (media is null) {
            _logger.LogWarning("Debriding request with null media object.");
            continue;
         }
         _logger.LogInformation("Processing debriding request for {Title}", media.Title);

         try {
            // Trouver un débrideur qui peut gérer au moins un des liens du média
            IDebriderPlugin? debrider = _debriderPlugins.FirstOrDefault(p => media.Links.Any(p.CanDebride));
            if (debrider is null) {
               _logger.LogWarning("No debrider found for any links in {Title}", media.Title);
               continue;
            }

            if (!debrider.IsReady) {
               _logger.LogWarning("Debrider {Name} is not ready (not configured properly).", debrider.Name);
               continue;
            }

            MediaBase debridedMedia = await debrider.DebrideAsync(media);

            // Mettre en file d'attente chaque lien débridé
            foreach (MediaLink finalLink in debridedMedia.Links) {
               DownloadItem downloadItem = new DownloadItem(finalLink, request.TargetPath);
               await _downloadChannel.Writer.WriteAsync(downloadItem, stoppingToken);
               _logger.LogInformation("Successfully queued {Url} for download.", finalLink.Url);
            }

         } catch (OperationCanceledException) {
            _logger.LogWarning("Debriding worker is stopping.");
            break;
         } catch (Exception ex) {
            _logger.LogError(ex, "An error occurred during debriding of {Title}", media.Title);
         }
      }
   }
}
