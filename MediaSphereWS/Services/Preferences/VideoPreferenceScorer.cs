using MediaSphereCore.Enums;
using MediaSphereCore.Media;
using MediaSphereCore.Media.Video;
using MediaSphereWS.Interfaces.Services;
using MediaSphereWS.Models.Preferences;

namespace MediaSphereWS.Services.Preferences;

[RegisterSingleton]
public sealed class VideoPreferenceScorer : IMediaPreferenceScorer {
   public bool CanScore(MediaBase media) => media is VideoMedia;

   public int CalculateScore(MediaBase media, MediaPreferencesSettings preferences) {
      if (media is not VideoMedia video) return 0;
      VideoPreferencesSettings videoPrefs = preferences.Video;

      // --- Score Qualité (première règle qui correspond gagne) ---
      int qualityScore = 0;
      for (int i = 0; i < videoPrefs.QualityRules.Count; i++) {
         if (videoPrefs.QualityRules[i].Matches(video)) {
            qualityScore = (videoPrefs.QualityRules.Count - i) * 10;
            break;
         }
      }

      // --- Score Langue ---
      int bestLangRank = int.MaxValue;
      if (video.AudioLanguages.Count > 0 && videoPrefs.PreferredLanguages.Count > 0) {
         foreach (AudioLanguage lang in video.AudioLanguages) {
            int idx = videoPrefs.PreferredLanguages.IndexOf(lang);
            if (idx >= 0 && idx < bestLangRank) {
               bestLangRank = idx;
            }
         }
      }

      int langScore = 0;
      if (bestLangRank != int.MaxValue) {
         langScore = (videoPrefs.PreferredLanguages.Count - bestLangRank) * 100;
      }

      // Bonus MULTI si activé
      if (videoPrefs.PreferMulti && video.IsMulti && (bestLangRank != int.MaxValue || videoPrefs.PreferredLanguages.Count == 0)) {
         langScore += 50;
      }

      // --- Arbitrage Qualité vs Langue ---
      if (videoPrefs.PriorityOrder == PreferencePriority.LanguageFirst) {
         return (langScore * 1000) + qualityScore;
      }
      return (qualityScore * 1000) + langScore;
   }
}
