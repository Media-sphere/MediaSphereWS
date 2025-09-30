namespace MediaSphereCore.Media;
public class MovieMedia : MediaBase {
   public override ContentType Type => ContentType.Movie;
   public int? Year { get; set; }
   public string? Language { get; set; }
}
