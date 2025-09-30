namespace MediaSphereCore.Media.Video; 
public class AnimeMedia : SeriesMedia {
   /// <summary>
   /// Langues de sous-titres (utile surtout pour animés).
   /// </summary>
   public List<SubtitleLanguage> Subtitles { get; set; } = [];
}
