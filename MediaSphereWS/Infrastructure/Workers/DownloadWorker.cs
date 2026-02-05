using DownloaderNET;
using MediaSphereWS.Infrastructure.Messaging;

namespace MediaSphereWS.Infrastructure.Workers;

/// <summary>
/// Background service that processes the download queue from the DownloadChannel.
/// </summary>
[RegisterHostedService]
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
            // Début de downloader
            var filePath = Path.Combine(AppContext.BaseDirectory, "test.mkv");

            if (File.Exists(filePath)) File.Delete(filePath);

            Downloader downloader = new Downloader(item.Link.Url, filePath);

            DateTimeOffset startTime = DateTimeOffset.UtcNow;

            downloader.OnProgress += (chunks, fileQueue) => {
               Int32 progress = (Int32)Math.Round(chunks.Sum(m => m.Progress) / chunks.Count);
               _logger.LogInformation("Download progress {Progress}", progress);
            };

            downloader.OnComplete += (contentSize, ex) => {
               TimeSpan elapsed = DateTimeOffset.UtcNow - startTime;
               double speed = contentSize / elapsed.TotalSeconds;
               _logger.LogInformation("Downloaded {Title} in {Elapsed} (avg {Speed})",
                  contentSize.ToMemoryMensurableUnit(), elapsed, speed.ToMemoryMensurableUnit());
               downloader.Dispose();
               return Task.CompletedTask;
            };

            //await downloader.Download(stoppingToken);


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
