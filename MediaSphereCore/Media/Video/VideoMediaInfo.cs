using MediaSphereCore.Links;

namespace MediaSphereCore.Media.Video;

public struct VideoMediaInfo {
   public VideoQualityLevel Quality { get; set; }
   public List<AudioLanguage> AudioLanguages { get; set; }
   public List<SubtitleLanguage> Subtitles { get; set; }
   public int? Year { get; set; }
   public int? Season { get; set; }
   public int? Episode { get; set; }
   public bool IsMulti { get; set; }
}