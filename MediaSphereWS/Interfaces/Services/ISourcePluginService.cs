using MediaSphereCore.Enums;
using MediaSphereCore.Media;

namespace MediaSphereWS.Interfaces.Services;

public interface ISourcePluginService {
    Task<IEnumerable<MediaBase>> SearchAsync(string query, MediaType type);
    Task<IEnumerable<MediaBase>> GetLatestMediaAsync(MediaType type);
    Task<IEnumerable<MediaBase>> GetMediaDetailsAsync(MediaBase media);
}
