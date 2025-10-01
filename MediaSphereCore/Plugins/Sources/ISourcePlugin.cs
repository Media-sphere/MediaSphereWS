using MediaSphereCore.Media;

/// <summary>
/// Interface de base pour un plugin de source (torrent, direct download...).
/// </summary>
namespace MediaSphereCore.Plugins.Sources; 
public interface ISourcePlugin {
   /// <summary>
   /// Nom unique du plugin
   /// </summary>
   string Name { get; }

   /// <summary>
   /// Retourne les types de contenu supportés par la source.
   /// Exemple: Movies, Series, Anime...
   /// </summary>
   IEnumerable<MediaType> GetSupportedMediaTypes();

   /// <summary>
   /// Lance une recherche dans la source.
   /// </summary>
   /// <param name="query">Terme recherché (titre, mot-clé...)</param>
   /// <param name="type">Filtre sur le type de contenu demandé</param>
   /// <param name="limit">Optionnel, nombre max de résultats</param>
   /// <returns>Liste de médias correspondant à la recherche</returns>
   Task<IEnumerable<MediaBase>> SearchAsync(string query, MediaType type, int limit = 20);
}
