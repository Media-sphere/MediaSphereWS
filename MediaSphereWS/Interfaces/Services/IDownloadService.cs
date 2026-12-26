using MediaSphereCore.Media;

namespace MediaSphereWS.Interfaces.Services;

/// <summary>
/// Service pour gérer la file d'attente et le processus de téléchargement des médias.
/// </summary>
public interface IDownloadService {
   /// <summary>
   /// Ajoute un média à la file d'attente de téléchargement (via débridage si nécessaire).
   /// </summary>
   /// <param name="media">Le média à télécharger.</param>
   Task DownloadMediaAsync(MediaBase media);

   Task PauseDownloadAsync(Guid trackingId);

   Task ResumeDownloadAsync(Guid trackingId);

   Task CancelDownloadAsync(Guid trackingId);
}
