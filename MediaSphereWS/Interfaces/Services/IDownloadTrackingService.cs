using MediaSphereWS.Models;
using MediaSphereCore.Enums;

namespace MediaSphereWS.Interfaces.Services;

public interface IDownloadTrackingService {
    event Action<DownloadProgressInfo>? OnDownloadUpdated;
    event Action<Guid>? OnDownloadRemoved;

    void AddOrUpdateDownload(DownloadProgressInfo info);
    DownloadProgressInfo? GetDownload(Guid id);
    IEnumerable<DownloadProgressInfo> GetAllDownloads();
    void RemoveDownload(Guid id);
}