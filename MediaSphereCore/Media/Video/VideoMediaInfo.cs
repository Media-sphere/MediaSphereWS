using MediaSphereCore.Links;

namespace MediaSphereCore.Media.Video;

public struct VideoMediaInfo {
   public string Title { get; set; }
   public int? Year { get; set; }
   public bool IsMulti { get; set; }
   public AudioLanguage[] AudioLanguages { get; set; }
   public VideoQualityLevel Quality { get; set; }
   public SubtitleLanguage[] Subtitles { get; set; }
   public int? Season { get; set; }
   public int? Episode { get; set; }
}