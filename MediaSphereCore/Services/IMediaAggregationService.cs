using MediaSphereCore.Media;

namespace MediaSphereCore.Services;

/// <summary>
/// Service d'aggrégation des médias pour regrouper les doublons (différentes qualités, sources, etc.)
/// </summary>
public interface IMediaAggregationService {
    IEnumerable<MediaBase> Aggregate(IEnumerable<MediaBase> mediaItems);
}
