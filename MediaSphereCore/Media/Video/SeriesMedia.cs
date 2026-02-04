using MediaSphereCore.Enums;
using MediaSphereCore.Links;
using System.Text.Json.Serialization;

namespace MediaSphereCore.Media.Video; 
/// <summary>
/// Représente une série complète (avec saisons/épisodes).
/// </summary>
public class SeriesMedia : VideoMedia {
   [JsonIgnore]
   public override MediaType Type => MediaType.Series;
   public List<SeasonInfo> Seasons { get; set; } = [];
}

public class SeasonInfo {
   public int SeasonNumber { get; set; }
   public List<EpisodeInfo> Episodes { get; set; } = [];
}

public class EpisodeInfo {
   public List<MediaLink> Links { get; set; } = [];
}