using MediaSphereWS.Models;
using MediaSphereCore.Enums;

namespace MediaSphereWS.Interfaces.Services;

public interface IDownloadTrackingService {
    void AddOrUpdateDownload(DownloadProgressInfo info);
    DownloadProgressInfo? GetDownload(Guid id);
    IEnumerable<DownloadProgressInfo> GetAllDownloads();
    void RemoveDownload(Guid id);
}