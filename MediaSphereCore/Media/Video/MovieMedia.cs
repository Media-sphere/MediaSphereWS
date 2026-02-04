using MediaSphereCore.Media.Video;

namespace MediaSphereCore.Media;
public class MovieMedia : VideoMedia {
   public override MediaType Type => MediaType.Movie;
   public int? Year { get; set; }
}
