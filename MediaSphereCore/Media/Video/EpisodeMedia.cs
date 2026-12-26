using MediaSphereCore.Enums;
using System.Text.Json.Serialization;

namespace MediaSphereCore.Media.Video;

public class EpisodeMedia : VideoMedia {
   /// <summary>
   /// Type du média parent (ex: Anime ou Series) pour aiguiller le dossier de sortie.
   /// </summary>
   public MediaType ParentType { get; set; } = MediaType.Series;

   [JsonIgnore]
   public override MediaType Type => ParentType switch {
      MediaType.Anime => MediaType.Anime,
      MediaType.Series => MediaType.Series,
      _ => MediaType.Episode
   };

   public int SeasonNumber { get; set; }
   /// <summary>
   /// Numéro d'épisode (0 = épisode 0 / spécial, null = saison complète / pack sans épisode précis).
   /// </summary>
   public int? EpisodeNumber { get; set; }

   /// <summary>
   /// Titre spécifique de l'épisode si disponible (ex: nom de l'épisode hors nom de la série).
   /// </summary>
   public string? EpisodeTitle { get; set; }
}
