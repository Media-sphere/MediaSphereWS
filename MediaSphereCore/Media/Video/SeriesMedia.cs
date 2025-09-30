namespace MediaSphereCore.Media.Video; 
/// <summary>
/// Représente une série complète (avec saisons/épisodes).
/// </summary>
public class SeriesMedia : MediaBase {
   public override MediaType Type => MediaType.Series;

   public List<SeasonMedia> Seasons { get; set; } = [];
}

public class SeasonMedia {
   public int SeasonNumber { get; set; }
   public List<EpisodeMedia> Episodes { get; set; } = new();
}
