using MediaSphereCore.Services;
using MediaSphereCore.Links;
using MediaSphereWS.Infrastructure.Messaging;

namespace MediaSphereWS.Services;

/// <summary>
/// Service public pour initier des téléchargements.
/// Il agit comme une façade en ajoutant des éléments au canal de téléchargement.
/// </summary>
[RegisterTransient]
public class DownloadService(DownloadChannel channel, ILogger<DownloadService> logger) : IDownloadService {
   private readonly DownloadChannel _channel = channel;
   private readonly ILogger<DownloadService> _logger = logger;

   /// <summary>
   /// Ajoute un lien média à la file d'attente de téléchargement.
   /// </summary>
   public async Task AddToQueueAsync(MediaLink link, string targetPath) {
      var downloadItem = new DownloadItem(link, targetPath);
      await _channel.Writer.WriteAsync(downloadItem);
      _logger.LogInformation("Added to download queue: {Url}", link.Url);
   }
}
