namespace MediaSphereCore.Media.Video;
/// <summary>
/// Représente un épisode individuel d’une série.
/// </summary>
public class EpisodeMedia : MediaBase {
   public int SeasonNumber { get; set; }
   public int EpisodeNumber { get; set; }

   public string? Language { get; set; }
   public int? Year { get; set; }

   public override MediaType Type => throw new NotImplementedException();
}