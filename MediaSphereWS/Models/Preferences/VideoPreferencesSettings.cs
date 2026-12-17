using MediaSphereCore.Enums;
using MediaSphereCore.Media.Video;

namespace MediaSphereWS.Models.Preferences;

public class VideoPreferencesSettings {
   public PreferencePriority PriorityOrder { get; set; } = PreferencePriority.QualityFirst;
   public bool PreferMulti { get; set; } = true;

   public List<VideoQualityRule> QualityRules { get; set; } = [
      new() { Quality = VideoQualityLevel.UHD, ReleaseType = VideoReleaseType.WebDl },
      new() { Quality = VideoQualityLevel.UHD, ReleaseType = VideoReleaseType.BluRay },
      new() { Quality = VideoQualityLevel.FHD, ReleaseType = VideoReleaseType.WebDl },
      new() { Quality = VideoQualityLevel.FHD, ReleaseType = VideoReleaseType.BluRay }
   ];

   public List<AudioLanguage> PreferredLanguages { get; set; } = [
      AudioLanguage.VFF,
      AudioLanguage.VF
   ];
}

public class VideoQualityRule {
   public VideoQualityLevel? Quality { get; set; }
   public VideoReleaseType? ReleaseType { get; set; }
   public VideoCodec? Codec { get; set; }

   public bool Matches(VideoMedia video) {
      if (Quality.HasValue && video.Quality != Quality.Value) return false;
      if (ReleaseType.HasValue && video.ReleaseType != ReleaseType.Value) return false;
      if (Codec.HasValue && video.Codec != Codec.Value) return false;
      return true;
   }
}
