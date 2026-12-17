using MediaSphereCore.Enums;
using MediaSphereWS.Interfaces.Services;
using MediaSphereWS.Models;
using MediaSphereWS.Models.Preferences;

namespace MediaSphereWS.Tests.Fixtures;

public class FakeSettingsService : ISettingsService {
   public AppSettings Settings { get; set; } = new AppSettings {
      UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36",
      Preferences = new MediaPreferencesSettings {
         Video = new VideoPreferencesSettings {
            PreferMulti = true,
            PriorityOrder = PreferencePriority.QualityFirst,
            QualityRules = [
               new() { Quality = VideoQualityLevel.UHD, ReleaseType = VideoReleaseType.BluRay },
               new() { Quality = VideoQualityLevel.UHD, ReleaseType = VideoReleaseType.WebDl },
               new() { Quality = VideoQualityLevel.FHD, ReleaseType = VideoReleaseType.WebDl },
               new() { Quality = VideoQualityLevel.HD }
            ],
            PreferredLanguages = [AudioLanguage.VFF, AudioLanguage.VF, AudioLanguage.VQF, AudioLanguage.VO]
         }
      }
   };

   public void SaveSettings() { }
   public void LoadSettings() { }
}
