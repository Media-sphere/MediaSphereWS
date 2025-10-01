
namespace MediaSphereCore.Media;
public class MovieMedia : MediaBase {
   public override MediaType Type => MediaType.Movie;
   public int? Year { get; set; }
   public string? Language { get; set; }
}
