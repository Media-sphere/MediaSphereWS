using MediaSphereCore.Media;

namespace MediaSphereCore.Services;

/// <summary>
/// Service d'agrégation des médias pour regrouper les doublons (différentes qualités, sources, etc.) et classer par pertinence.
/// </summary>
public interface IMediaAggregationService {
    IEnumerable<MediaBase> Aggregate(IEnumerable<MediaBase> mediaItems);
    IEnumerable<MediaBase> SortByRelevance(IEnumerable<MediaBase> mediaItems, string query);
}
