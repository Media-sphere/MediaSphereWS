using MediaSphereCore.Media;
using MediaSphereCore.Media.Video;
using MediaSphereCore.Services;

namespace MediaSphereWS.Services;

[RegisterSingleton]
public class MediaAggregationService : IMediaAggregationService {
    public IEnumerable<MediaBase> Aggregate(IEnumerable<MediaBase> mediaItems) {
        return mediaItems;
    }

    private string GetAggregationKey(MediaBase media) {
        string baseKey = $"{media.Type}_{media.Title.ToLowerInvariant()}";

        if (media is MovieMedia movie) {
            return $"{baseKey}_{movie.Year}";
        }

        if (media is EpisodeMedia episode) {
            return $"{baseKey}_S{episode.SeasonNumber}E{episode.EpisodeNumber}";
        }

        return baseKey;
    }
}
