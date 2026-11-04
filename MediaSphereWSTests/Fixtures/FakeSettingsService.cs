using MediaSphereCore.Enums;
using MediaSphereWS.Interfaces.Services;
using MediaSphereWS.Models;

namespace MediaSphereWS.Tests.Fixtures;

public class FakeSettingsService : ISettingsService {
   public AppSettings Settings { get; set; } = new AppSettings {
      UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36",
      Preferences = new MediaPreferencesSettings {
         PreferMulti = true,
         PriorityOrder = PreferencePriority.QualityFirst,
         PreferredResolutions = [VideoQualityLevel.UHD, VideoQualityLevel.FHD, VideoQualityLevel.HD, VideoQualityLevel.SD],
         PreferredReleaseTypes = [VideoReleaseType.BluRay, VideoReleaseType.WebDl, VideoReleaseType.Rip, VideoReleaseType.Light],
         PreferredLanguages = [AudioLanguage.VFF, AudioLanguage.VF, AudioLanguage.VQF, AudioLanguage.VO]
      }
   };

   public void SaveSettings() { }
   public void LoadSettings() { }
}
