using MediaSphereCore.Enums;
using MediaSphereCore.Media;

namespace MediaSphereWS.Interfaces.Services;

/// <summary>
/// Strategy interface for aggregating media items of a specific <see cref="MediaType"/>
/// coming from the same source.
/// </summary>
public interface IMediaTypeAggregator {
   bool CanAggregate(MediaType mediaType);
   IEnumerable<MediaBase> Aggregate(IEnumerable<MediaBase> sourceItems, MediaType mediaType);
}
