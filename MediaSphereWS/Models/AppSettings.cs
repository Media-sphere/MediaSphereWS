using DownloaderNET;
using MediaSphereCore.Enums;

namespace MediaSphereWS.Models;

public class AppSettings {
   public const string SectionName = "MediaSphere";
   public DownloaderSettings Downloader { get; set; } = new DownloaderSettings();
   public MediaPreferencesSettings Preferences { get; set; } = new MediaPreferencesSettings();
   public List<string> ObservatoryUrls { get; set; } = ["https://raw.githubusercontent.com/Media-sphere/Observatory/master/almanac.json"];
   public string UserAgent { get; set; } = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";
   public string UserAgentUpdateUrl { get; set; } = "https://jnrbsn.github.io/user-agents/user-agents.json";
}

public class MediaPreferencesSettings {
   public PreferencePriority PriorityOrder { get; set; } = PreferencePriority.QualityFirst;
   public bool PreferMulti { get; set; } = true;

   public List<VideoQualityLevel> PreferredResolutions { get; set; } = [
      VideoQualityLevel.UHD,
      VideoQualityLevel.FHD,
      VideoQualityLevel.HD,
      VideoQualityLevel.SD
   ];

   public List<VideoReleaseType> PreferredReleaseTypes { get; set; } = [
      VideoReleaseType.WebDl,
      VideoReleaseType.BluRay,
      VideoReleaseType.Rip,
      VideoReleaseType.Light
   ];

   public List<AudioLanguage> PreferredLanguages { get; set; } = [
      AudioLanguage.VFF,
      AudioLanguage.VF,
      AudioLanguage.VQF,
      AudioLanguage.VO
   ];
}

public class DownloaderSettings : Settings {
   public int MaxConcurrentDownloads { get; set; } = 10;
   public DownloaderSettings() {
      Parallel = 8;
      BufferSize = 4096;
      UpdateTime = 1000;
      Timeout = 30000;
   }
}
