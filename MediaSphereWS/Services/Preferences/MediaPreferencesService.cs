using MediaSphereCore.Media;
using MediaSphereWS.Interfaces.Services;
using MediaSphereWS.Models.Preferences;

namespace MediaSphereWS.Services.Preferences;

[RegisterSingleton]
public sealed class MediaPreferencesService(
   ISettingsService settingsService,
   IEnumerable<IMediaPreferenceScorer> scorers) : IMediaPreferencesService {
   private readonly ISettingsService _settingsService = settingsService;
   private readonly IReadOnlyList<IMediaPreferenceScorer> _scorers = scorers.ToList();

   public int CalculateScore(MediaBase media) =>
      CalculateScore(media, _settingsService.Settings.Preferences);

   public int CalculateScore(MediaBase media, MediaPreferencesSettings preferences) {
      IMediaPreferenceScorer? scorer = _scorers.FirstOrDefault(s => s.CanScore(media));
      return scorer?.CalculateScore(media, preferences) ?? 0;
   }

   public IEnumerable<T> SortByPreferences<T>(IEnumerable<T> variants) where T : MediaBase =>
      SortByPreferences(variants, _settingsService.Settings.Preferences);

   public IEnumerable<T> SortByPreferences<T>(IEnumerable<T> variants, MediaPreferencesSettings preferences) where T : MediaBase =>
      variants.OrderByDescending(v => CalculateScore(v, preferences));
}
