using MediaSphereCore.Enums;

namespace MediaSphereCore.Media.Video;

public struct VideoMediaInfo {
   public string Title { get; set; }
   public int? Year { get; set; }
   public bool IsMulti { get; set; }
   public bool HasAudioDescription { get; set; }
   public IList<AudioLanguage> AudioLanguages { get; set; }
   public VideoQualityLevel Quality { get; set; }
   public VideoReleaseType ReleaseType { get; set; }
   public VideoCodec Codec { get; set; }
   public IList<SubtitleLanguage> Subtitles { get; set; }
   public int? Season { get; set; }
   public int? Episode { get; set; }
}