using MediaSphereCore.Enums;

namespace MediaSphereCore.Media.Video;
public class EpisodeMedia : VideoMedia {
   public override MediaType Type => MediaType.Video;
   public int SeasonNumber { get; set; }
   public int EpisodeNumber { get; set; }
}
