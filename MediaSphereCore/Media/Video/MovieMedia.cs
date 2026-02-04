using MediaSphereCore.Enums;
using MediaSphereCore.Media.Video;
using System.Text.Json.Serialization;

namespace MediaSphereCore.Media;
public class MovieMedia : VideoMedia {
   [JsonIgnore]
   public override MediaType Type => MediaType.Movie;
}
