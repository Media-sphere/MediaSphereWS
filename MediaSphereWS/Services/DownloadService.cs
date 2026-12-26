using MediaSphereCore.Media;
using MediaSphereCore.Media.Video;
using MediaSphereCore.Enums;
using MediaSphereCore.Links;
using MediaSphereWS.Infrastructure.Messaging;
using MediaSphereWS.Infrastructure.Storage;
using MediaSphereWS.Models;
using MediaSphereWS.Interfaces.Services;

namespace MediaSphereWS.Services;

[RegisterTransient]
public class DownloadService(
    DebridingChannel debridingChannel,
    DownloadChannel downloadChannel,
    IDownloadTrackingService trackingService,
    ISettingsService settingsService,
    ILogger<DownloadService> logger) : IDownloadService {
   private readonly DebridingChannel _debridingChannel = debridingChannel;
   private readonly DownloadChannel _downloadChannel = downloadChannel;
   private readonly IDownloadTrackingService _trackingService = trackingService;
   private readonly ISettingsService _settingsService = settingsService;
   private readonly ILogger<DownloadService> _logger = logger;

   public async Task DownloadMediaAsync(MediaBase media) {
      string baseDir = EnsureDownloadDirectory(media.Type);
      MediaOrganizationSettings orgSettings = _settingsService.Settings.Organization;
      string targetPath = MediaFileOrganizer.ResolveDirectory(baseDir, media, orgSettings);
      string? customFileName = MediaFileOrganizer.ResolveFileNameBase(media, orgSettings);
      Guid trackingId = Guid.NewGuid();

      // Initialiser le tracking avec un CTS dès le début
      DownloadProgressInfo info = new DownloadProgressInfo {
         Id = trackingId,
         Title = media.Title,
         Status = DownloadStatus.Queued,
         SourceName = media.SourceName,
         Image = media.Image,
         MediaType = media.Type,
         SeasonNumber = media is EpisodeMedia ep ? ep.SeasonNumber : null,
         EpisodeNumber = media is EpisodeMedia ep2 ? ep2.EpisodeNumber : null,
         Cts = new CancellationTokenSource()
      };
      _trackingService.AddOrUpdateDownload(info);

      // Si le média dispose d'un lien direct prêt à télécharger (Raw), on bypass le débridage
      MediaLink? rawDirectLink = media.Links.FirstOrDefault(l => l.IsDirect && l.DirectType == DirectLinkType.Raw);
      if (rawDirectLink is not null) {
         await _downloadChannel.Writer.WriteAsync(new DownloadRequest(trackingId, rawDirectLink, targetPath, customFileName));
         _logger.LogInformation("Media {Title} added directly to download queue with ID {Id}", media.Title, trackingId);
         return;
      }

      DebridRequest request = new(trackingId, media, targetPath, customFileName);

      await _debridingChannel.Writer.WriteAsync(request);
      _logger.LogInformation("Media {Title} added to debriding queue with ID {Id}", media.Title, trackingId);
   }

   public async Task PauseDownloadAsync(Guid trackingId) {
      var progress = _trackingService.GetDownload(trackingId);
      if (progress?.Status == DownloadStatus.Downloading && progress.PauseAction is not null) {
         await progress.PauseAction();
      }
   }

   public async Task ResumeDownloadAsync(Guid trackingId) {
      var progress = _trackingService.GetDownload(trackingId);
      if (progress?.Status == DownloadStatus.Paused && progress.ResumeAction is not null) {
         await progress.ResumeAction();
      }
   }

   public Task CancelDownloadAsync(Guid trackingId) {
      var progress = _trackingService.GetDownload(trackingId);
      if (progress is null) return Task.CompletedTask;

      if (progress.Cts is not null && !progress.Cts.IsCancellationRequested) {
         progress.Cts.Cancel();
      }

      if (progress.Status == DownloadStatus.Paused) {
         _trackingService.Cancel(trackingId);
      }
      return Task.CompletedTask;
   }

   private string EnsureDownloadDirectory(MediaType type) {
      string typeDir = _settingsService.Settings.MediaPaths.GetPath(type);

      if (!Directory.Exists(typeDir)) {
         Directory.CreateDirectory(typeDir);
      }

      return typeDir;
   }
}
