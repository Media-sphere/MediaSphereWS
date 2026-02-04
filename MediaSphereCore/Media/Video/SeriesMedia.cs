using MediaSphereCore.Enums;
using MediaSphereCore.Links;

namespace MediaSphereCore.Media.Video; 
/// <summary>
/// Représente une série complète (avec saisons/épisodes).
/// </summary>
public class SeriesMedia : VideoMedia {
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