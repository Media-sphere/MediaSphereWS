using MediaSphereCore.Enums;
using MediaSphereCore.Media;

/// <summary>
/// Interface de base pour un plugin de source (torrent, direct download...).
/// </summary>
namespace MediaSphereCore.Plugins.Sources; 
public interface ISourcePlugin : IPlugin {
   /// <summary>
   /// Retourne les types de contenu supportés par la source.
   /// Exemple: Movies, Series, Anime...
   /// </summary>
   IEnumerable<MediaType> GetSupportedMediaTypes();

   /// <summary>
   /// Méthode permettant de déterminé si le plugin a une fonctionnalité de recherche par type de média
   /// </summary>
   /// <param name="mediaType">Type de media que l'ont souhaite faire une recherche</param>
   /// <returns>True si la recherche est possible, False sinon</returns>
   bool CanSearch(MediaType mediaType);

   /// <summary>
   /// Méthode permettant de déterminé si le plugin a une fonctionnalité de récupération des dernières sorties par type de média
   /// </summary>
   /// <param name="mediaType">Le type de media</param>
   /// <returns>True si on peut récupéré les derniers élément du type de media, False sinon</returns>
   bool CanGetLatests(MediaType mediaType);

   /// <summary>
   /// Lance une recherche dans la source.
   /// </summary>
   /// <param name="query">Terme recherché (titre, mot-clé...)</param>
   /// <param name="type">Filtre sur le type de contenu demandé</param>
   /// <param name="limit">Optionnel, nombre max de résultats</param>
   /// <returns>Liste de médias correspondant à la recherche</returns>
   Task<IEnumerable<MediaBase>> SearchAsync(string query, MediaType type, int limit = 20);

   /// <summary>
   /// Demande de récupère des derniers éléments du type de media demandé
   /// </summary>
   /// <param name="type">Les nouveaux type de média</param>
   /// <param name="subcatorie">Une sous categorie par type de média si besoin (attention, il faudra lister les sous catégorie par type si présent)</param>
   /// <returns>La liste des derniers éléments disponible du type de media présicé</returns>
   Task<IEnumerable<MediaBase>> GetLatestsAsync(MediaType type, string? subcatorie = null);

   /// <summary>
   /// Récupère les détails complets d'un média.
   /// Si le média fourni a déjà toutes les infos (ex: Nyaa), on peut le retourner directement (ou une liste le contenant).
   /// Sinon, on va chercher sur la source les différentes versions/qualités disponibles pour ce média.
   /// </summary>
   /// <param name="media">Le média partiel récupéré lors d'une recherche ou des dernières sorties.</param>
   /// <returns>Une liste de versions complètes du média.</returns>
   Task<IEnumerable<MediaBase>> GetMediaDetailsAsync(MediaBase media);
}
