using System.Threading.Channels;
using MediaSphereCore.Links;
using MediaSphereCore.Services;

namespace MediaSphereWS.Services;

/// <summary>
/// Implémentation du service de téléchargement utilisant des canaux .NET pour gérer une file d'attente.
/// </summary>
public class DownloadService : IDownloadService, IHostedService {
   private readonly Channel<DownloadItem> _queue;
   private readonly ILogger<DownloadService> _logger;

   public DownloadService(ILogger<DownloadService> logger) {
      _logger = logger;
      // Channel avec une capacité illimitée
      _queue = Channel.CreateUnbounded<DownloadItem>();
   }

   /// <summary>
   /// Ajoute un élément à la file de téléchargement.
   /// </summary>
   public async Task AddToQueueAsync(MediaLink link, string targetPath) {
      var downloadItem = new DownloadItem(link, targetPath);
      await _queue.Writer.WriteAsync(downloadItem);
      _logger.LogInformation("Added to download queue: {Url}", link.Url);
   }

   /// <summary>
   /// Démarré par l'hôte pour commencer à traiter la file en arrière-plan.
   /// </summary>
   public Task StartAsync(CancellationToken cancellationToken) {
      _logger.LogInformation("Download service is starting.");
      Task.Run(async () => await ProcessQueueAsync(cancellationToken));
      return Task.CompletedTask;
   }

   /// <summary>
   /// Tâche de longue durée qui lit depuis le canal et traite chaque élément.
   /// </summary>
   private async Task ProcessQueueAsync(CancellationToken cancellationToken) {
      await foreach (var item in _queue.Reader.ReadAllAsync(cancellationToken)) {
         _logger.LogInformation("Starting download of {Url} to {TargetPath}", item.Link.Url, item.TargetPath);
         try {
            // --- SIMULATION DE TÉLÉCHARGEMENT ---
            // La logique de téléchargement réelle (ex: avec HttpClient) irait ici.
            await Task.Delay(TimeSpan.FromSeconds(10), cancellationToken); // Simule un téléchargement de 10s
                                                                           // TODO: Mettre à jour le statut via WebSocket

            _logger.LogInformation("Finished download of {Url}", item.Link.Url);
         } catch (OperationCanceledException) {
            _logger.LogWarning("Download cancelled.");
            break;
         } catch (Exception ex) {
            _logger.LogError(ex, "An error occurred during download of {Url}.", item.Link.Url);
            // TODO: Mettre à jour le statut via WebSocket (erreur)
         }
      }
   }

   /// <summary>
   /// Arrête le service.
   /// </summary>
   public Task StopAsync(CancellationToken cancellationToken) {
      _logger.LogInformation("Download service is stopping.");
      _queue.Writer.Complete();
      return Task.CompletedTask;
   }

   // Classe interne pour stocker les informations de téléchargement
   private record DownloadItem(MediaLink Link, string TargetPath);
}
