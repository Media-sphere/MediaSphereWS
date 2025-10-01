using MediaSphereCore.Links;

namespace MediaSphereCore.Media; 
/// <summary>
/// Classe de base pour tous les médias (film, série, anime, musique...).
/// </summary>
public abstract class MediaBase {
   /// <summary>
   /// Identifiant unique donné par la source.
   /// </summary>
   public string SourceId { get; set; } = string.Empty;

   /// <summary>
   /// Nom ou identifiant du plugin source.
   /// </summary>
   public string SourceName { get; set; } = string.Empty;

   /// <summary>
   /// Type de contenu (Movie, Series, Anime...).
   /// </summary>
   public abstract MediaType Type { get; }

   /// <summary>
   /// Titre brut tel que fourni par la source.
   /// 
   /// Propriété obligatoire
   /// </summary>
   public required string Title { get; set; };

   /// <summary>
   /// Liens associés au média (directs, torrents...).
   /// </summary>
   public List<MediaLink> Links { get; set; } = [];

   /// <summary>
   /// Métadonnées supplémentaires propres à la source.
   /// Au cas où, je ne sais pas encore comment ça va être utilisé
   /// </summary>
   public Dictionary<string, string> Metadata { get; set; } = [];
}
