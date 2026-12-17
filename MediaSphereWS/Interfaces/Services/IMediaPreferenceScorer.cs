using MediaSphereCore.Media;
using MediaSphereWS.Models.Preferences;

namespace MediaSphereWS.Interfaces.Services;

/// <summary>
/// Strategy interface for scoring a specific media category (Video, Book, Music, etc.)
/// according to user preferences.
/// </summary>
public interface IMediaPreferenceScorer {
   bool CanScore(MediaBase media);
   int CalculateScore(MediaBase media, MediaPreferencesSettings preferences);
}
