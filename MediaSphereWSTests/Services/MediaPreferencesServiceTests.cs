using MediaSphereCore.Enums;
using MediaSphereCore.Media.Video;
using MediaSphereWS.Models.Preferences;
using MediaSphereWS.Services.Preferences;
using MediaSphereWS.Tests.Fixtures;

namespace MediaSphereWS.Tests.Services;

public class MediaPreferencesServiceTests {
   [Fact]
   public void CalculateScore_CustomVideoRulesAndSingleLanguage_ShouldRankByRuleOrder() {
      var settingsService = new FakeSettingsService();
      var preferencesService = new MediaPreferencesService(settingsService, [new VideoPreferenceScorer()]);

      var prefs = new MediaPreferencesSettings {
         Video = new VideoPreferencesSettings {
            PriorityOrder = PreferencePriority.QualityFirst,
            PreferMulti = true,
            QualityRules = [
               new() { Quality = VideoQualityLevel.UHD, ReleaseType = VideoReleaseType.WebDl },
               new() { Quality = VideoQualityLevel.UHD, ReleaseType = VideoReleaseType.Light },
               new() { Quality = VideoQualityLevel.UHD, ReleaseType = VideoReleaseType.Rip },
               new() { Quality = VideoQualityLevel.FHD, ReleaseType = VideoReleaseType.WebDl }
            ],
            PreferredLanguages = [AudioLanguage.VFF]
         }
      };

      var uhdWebDl = new MovieMedia { Title = "Test", Quality = VideoQualityLevel.UHD, ReleaseType = VideoReleaseType.WebDl, AudioLanguages = [AudioLanguage.VFF] };
      var uhdLight = new MovieMedia { Title = "Test", Quality = VideoQualityLevel.UHD, ReleaseType = VideoReleaseType.Light, AudioLanguages = [AudioLanguage.VFF] };
      var uhdRip = new MovieMedia { Title = "Test", Quality = VideoQualityLevel.UHD, ReleaseType = VideoReleaseType.Rip, AudioLanguages = [AudioLanguage.VFF] };
      var fhdWebDl = new MovieMedia { Title = "Test", Quality = VideoQualityLevel.FHD, ReleaseType = VideoReleaseType.WebDl, AudioLanguages = [AudioLanguage.VFF] };
      var unmatched = new MovieMedia { Title = "Test", Quality = VideoQualityLevel.HD, ReleaseType = VideoReleaseType.Rip, AudioLanguages = [AudioLanguage.VO] };

      var sorted = preferencesService.SortByPreferences([unmatched, fhdWebDl, uhdRip, uhdLight, uhdWebDl], prefs).ToList();

      Assert.Equal([uhdWebDl, uhdLight, uhdRip, fhdWebDl, unmatched], sorted);
      Assert.Equal(0, preferencesService.CalculateScore(unmatched, prefs));
   }
}
