using MediaSphereWS.Infrastructure.Messaging;

namespace MediaSphereWS.Infrastructure.Workers;

/// <summary>
/// Background service that processes the download queue from the DownloadChannel.
/// </summary>
public class DownloadWorker : BackgroundService {
   private readonly ILogger<DownloadWorker> _logger;
   private readonly DownloadChannel _channel;

   public DownloadWorker(ILogger<DownloadWorker> logger, DownloadChannel channel) {
      _logger = logger;
      _channel = channel;
   }

   protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
      _logger.LogInformation("Download worker is starting.");
      await foreach (var item in _channel.Reader.ReadAllAsync(stoppingToken)) {
         _logger.LogInformation("Starting download of {Url} to {Path}", item.Link.Url, item.TargetPath);
         try {
            // --- SIMULATION DE TÉLÉCHARGEMENT ---
            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
            _logger.LogInformation("Finished download of {Url}", item.Link.Url);
         } catch (OperationCanceledException) {
            _logger.LogWarning("Download worker is stopping.");
            break;
         } catch (Exception ex) {
            _logger.LogError(ex, "An error occurred during download of {Url}", item.Link.Url);
         }
      }
   }
}
