using MediaSphereCore.Enums;
using System.Text.Json.Serialization;

namespace MediaSphereCore.Media.Video;
public class MovieMedia : VideoMedia {
   [JsonIgnore]
   public override MediaType Type => MediaType.Movie;
}
