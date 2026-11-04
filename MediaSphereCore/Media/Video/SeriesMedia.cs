using MediaSphereCore.Enums;
using MediaSphereCore.Helpers;
using System.Text.Json.Serialization;

namespace MediaSphereCore.Media.Video; 

/// <summary>
/// Représente une série complète (avec saisons/épisodes).
/// </summary>
public class SeriesMedia : VideoMedia {
   [JsonIgnore]
   public override MediaType Type => MediaType.Series;
   public List<SeasonInfo> Seasons { get; set; } = [];

   public override string? Size {
      get {
         if (!string.IsNullOrWhiteSpace(field)) return field;

         // Taille de la première saison ayant des épisodes
         var seasonWithEpisodes = Seasons.FirstOrDefault(s => s.Episodes.Count > 0);
         if (seasonWithEpisodes != null && !string.IsNullOrWhiteSpace(seasonWithEpisodes.Size)) {
            return seasonWithEpisodes.Size;
         }

         return null;
      }
      set => field = value;
   }
}

public class SeasonInfo {
   public int Number { get; set; }
   public string? SourceId { get; set; }
   public string? Image { get; set; }
   public int? Year { get; set; }
   public string? Description { get; set; }
   public List<EpisodeMedia> Episodes { get; set; } = [];

   public string? Size {
      get {
         if (Episodes.Count > 0) {
            long totalBytes = ByteSizeHelper.SumToBytes(Episodes.Select(e => e.Size));
            if (totalBytes > 0) {
               return ByteSizeHelper.Format(totalBytes);
            }
         }
         return null;
      }
   }
}
