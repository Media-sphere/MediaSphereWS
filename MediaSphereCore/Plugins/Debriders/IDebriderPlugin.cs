using MediaSphereCore.Links;

namespace MediaSphereCore.Plugins.Debriders;

/// <summary>
/// Interface de base pour un plugin de débrideur.
/// </summary>
public interface IDebriderPlugin {
   /// <summary>
   /// Nom unique du service de débridage (ex: "Real-Debrid").
   /// </summary>
   string Name { get; }

   /// <summary>
   /// Vérifie si ce plugin peut prendre en charge un lien de média spécifique.
   /// </summary>
   /// <param name="link">Le lien à vérifier.</param>
   /// <returns>True si le lien est supporté, sinon False.</returns>
   bool CanDebride(MediaLink link);

   /// <summary>
   /// Tente de convertir un lien (torrent, hébergeur) en un lien de téléchargement direct.
   /// </summary>
   /// <param name="link">Le lien d'origine.</param>
   /// <returns>Un nouveau MediaLink avec le protocole Direct et l'URL de téléchargement.</returns>
   Task<MediaLink> DebrideAsync(MediaLink link);
}
