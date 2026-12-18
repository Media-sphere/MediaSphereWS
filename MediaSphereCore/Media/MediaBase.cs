using System.Text.Json.Serialization;
using MediaSphereCore.Enums;
using MediaSphereCore.Links;
using MediaSphereCore.Media.Video;

namespace MediaSphereCore.Media;

/// <summary>
/// Classe de base pour tous les médias (film, série, anime, musique...).
/// </summary>
[JsonPolymorphic]
[JsonDerivedType(typeof(MovieMedia), typeDiscriminator: "Movie")]
[JsonDerivedType(typeof(SeriesMedia), typeDiscriminator: "Series")]
[JsonDerivedType(typeof(AnimeMedia), typeDiscriminator: "Anime")]
[JsonDerivedType(typeof(EpisodeMedia), typeDiscriminator: "Episode")]
[JsonDerivedType(typeof(BookMedia), typeDiscriminator: "Book")]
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
   public required string Title { get; set; }

   /// <summary>
   /// Année de sortie du média.
   /// </summary>
   public int? Year { get; set; }

   /// <summary>
   /// Image de présentation
   /// </summary>
   public string? Image { get; set; }

   /// <summary>
   /// Description ou synopsis du média.
   /// </summary>
   public string? Description { get; set; }

   /// <summary>
   /// Taille approximative du fichier (ex: "1.4 GiB", "700 Mo"), fournie à titre indicatif par la source.
   /// </summary>
   public virtual string? Size { get; set; }

   /// <summary>
   /// Liens associés au média (directs, torrents...).
   /// </summary>
   public List<MediaLink> Links { get; set; } = [];

   /// <summary>
   /// Déclinaisons / variantes du média (ex: différentes qualités, sources de release, langues).
   /// </summary>
   public List<MediaBase> Variants { get; set; } = [];

   /// <summary>
   /// Métadonnées supplémentaires propres à la source.
   /// Au cas où, je ne sais pas encore comment ça va être utilisé
   /// </summary>
   public Dictionary<string, string> Metadata { get; set; } = [];
}
