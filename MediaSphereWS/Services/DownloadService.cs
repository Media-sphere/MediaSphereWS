using MediaSphereCore.Services;
using MediaSphereCore.Links;
using MediaSphereWS.Infrastructure.Messaging;

namespace MediaSphereWS.Services;

/// <summary>
/// Service public pour initier des téléchargements.
/// Il agit comme une façade en ajoutant des éléments au canal de téléchargement.
/// </summary>
public class DownloadService : IDownloadService {
   private readonly DownloadChannel _channel;
   private readonly ILogger<DownloadService> _logger;

   public DownloadService(DownloadChannel channel, ILogger<DownloadService> logger) {
      _channel = channel;
      _logger = logger;
   }

   /// <summary>
   /// Ajoute un lien média à la file d'attente de téléchargement.
   /// </summary>
   public async Task AddToQueueAsync(MediaLink link, string targetPath) {
      var downloadItem = new DownloadItem(link, targetPath);
      await _channel.Writer.WriteAsync(downloadItem);
      _logger.LogInformation("Added to download queue: {Url}", link.Url);
   }
}
