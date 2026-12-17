using MediaSphereCore.Media;
using MediaSphereWS.Models.Preferences;

namespace MediaSphereWS.Interfaces.Services;

/// <summary>
/// Evaluates and ranks media variants according to the user's configured media preferences.
/// </summary>
public interface IMediaPreferencesService {
   int CalculateScore(MediaBase media);
   int CalculateScore(MediaBase media, MediaPreferencesSettings preferences);
   IEnumerable<T> SortByPreferences<T>(IEnumerable<T> variants) where T : MediaBase;
   IEnumerable<T> SortByPreferences<T>(IEnumerable<T> variants, MediaPreferencesSettings preferences) where T : MediaBase;
}
