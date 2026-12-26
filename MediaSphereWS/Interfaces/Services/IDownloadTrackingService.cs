using MediaSphereWS.Models;
using MediaSphereCore.Enums;

namespace MediaSphereWS.Interfaces.Services;

public interface IDownloadTrackingService {
   event Action<DownloadProgressInfo>? OnDownloadUpdated;
   event Action<Guid>? OnDownloadRemoved;

   void AddOrUpdateDownload(DownloadProgressInfo info);
   DownloadProgressInfo? GetDownload(Guid id);
   IEnumerable<DownloadProgressInfo> GetAllDownloads();
   void Complete(Guid id, long totalBytes);
   void Pause(Guid id);
   void Resume(Guid id);
   void Cancel(Guid id);
   void Fail(Guid id, string errorMessage);
   void RemoveDownload(Guid id);
}