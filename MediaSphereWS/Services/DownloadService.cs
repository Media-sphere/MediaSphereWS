using MediaSphereCore.Media;
using MediaSphereCore.Enums;
using MediaSphereWS.Infrastructure.Messaging;
using MediaSphereWS.Models;
using MediaSphereWS.Interfaces.Services;

namespace MediaSphereWS.Services;

[RegisterTransient]
public class DownloadService(
    DebridingChannel debridingChannel,
    IDownloadTrackingService trackingService,
    ILogger<DownloadService> logger) : IDownloadService {
   private readonly DebridingChannel _debridingChannel = debridingChannel;
   private readonly IDownloadTrackingService _trackingService = trackingService;
   private readonly ILogger<DownloadService> _logger = logger;

   public async Task DownloadMediaAsync(MediaBase media) {
      string targetPath = EnsureDownloadDirectory(media.Type);
      Guid trackingId = Guid.NewGuid();

      // Initialiser le tracking avec un CTS dès le début
      DownloadProgressInfo info = new DownloadProgressInfo {
         Id = trackingId,
         Title = media.Title,
         Status = DownloadStatus.Queued,
         SourceName = media.SourceName,
         Image = media.Image,
         MediaType = media.Type,
         Cts = new CancellationTokenSource()
      };
      _trackingService.AddOrUpdateDownload(info);

      DownloadRequest request = new DownloadRequest {
         Media = media,
         TargetPath = targetPath,
         TrackingId = trackingId
      };

      await _debridingChannel.Writer.WriteAsync(new DebridingItem(request));
      _logger.LogInformation("Media {Title} added to debriding queue with ID {Id}", media.Title, trackingId);
   }

   public Task CancelDownloadAsync(Guid trackingId) {
      var progress = _trackingService.GetDownload(trackingId);
      if (progress?.Cts is not null) {
         progress.Cts.Cancel();
      }
      return Task.CompletedTask;
   }

   private static string EnsureDownloadDirectory(MediaType type) {
      string baseDir = Path.Combine(AppContext.BaseDirectory, "Medias");
      string typeDir = Path.Combine(baseDir, type.ToString());

      if (!Directory.Exists(typeDir)) {
         Directory.CreateDirectory(typeDir);
      }

      return typeDir;
   }
}
