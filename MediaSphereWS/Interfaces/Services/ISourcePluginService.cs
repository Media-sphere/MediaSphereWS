using MediaSphereCore.Enums;
using MediaSphereCore.Media;

namespace MediaSphereWS.Interfaces.Services;

public interface ISourcePluginService {
   Task<IEnumerable<MediaBase>> SearchSourceAsync(string sourceName, string query, MediaType type);
   IEnumerable<string> GetAvailableSearchSources(MediaType type);
   Task<IEnumerable<MediaBase>> GetLatestMediaAsync(MediaType type);
   Task<MediaBase> GetMediaDetailsAsync(MediaBase media);
}
