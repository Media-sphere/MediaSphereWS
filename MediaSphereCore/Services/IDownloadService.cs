using MediaSphereCore.Links;

namespace MediaSphereCore.Services;

/// <summary>
/// Service pour gérer la file d'attente et le processus de téléchargement des médias.
/// </summary>
public interface IDownloadService {
   /// <summary>
   /// Ajoute un lien média à la file d'attente de téléchargement.
   /// </summary>
   /// <param name="link">Le lien direct du média à télécharger.</param>
   /// <param name="targetPath">Le chemin du dossier de destination.</param>
   Task AddToQueueAsync(MediaLink link, string targetPath);
}
