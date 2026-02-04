using MediaSphereCore.Enums;
using System.Text.Json.Serialization;

namespace MediaSphereCore.Media.Video;
public class EpisodeMedia : VideoMedia {
   [JsonIgnore]
   public override MediaType Type => MediaType.Episode;
   public int SeasonNumber { get; set; }
   public int EpisodeNumber { get; set; }
}
