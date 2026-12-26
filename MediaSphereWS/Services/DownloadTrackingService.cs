using MediaSphereWS.Models;
using System.Collections.Concurrent;
using MediaSphereWS.Interfaces.Services;

namespace MediaSphereWS.Services;

[RegisterSingleton]
public class DownloadTrackingService : IDownloadTrackingService {
   private readonly ConcurrentDictionary<Guid, DownloadProgressInfo> _downloads = new();

   public event Action<DownloadProgressInfo>? OnDownloadUpdated;
   public event Action<Guid>? OnDownloadRemoved;

   public void AddOrUpdateDownload(DownloadProgressInfo info) {
      _downloads.AddOrUpdate(info.Id, info, (_, _) => info);
      OnDownloadUpdated?.Invoke(info);
   }

   public DownloadProgressInfo? GetDownload(Guid id) => _downloads.GetValueOrDefault(id);

   public IEnumerable<DownloadProgressInfo> GetAllDownloads() => _downloads.Values;

   public void Complete(Guid id, long totalBytes) {
      if (_downloads.TryGetValue(id, out var info)) {
         info.Status = DownloadStatus.Completed;
         info.Progress = 100;
         info.TotalSize = totalBytes;
         info.DownloadedSize = totalBytes;
         info.Speed = 0;
         info.RemainingTime = null;
         OnDownloadUpdated?.Invoke(info);
      }
   }

   public void Pause(Guid id) {
      if (_downloads.TryGetValue(id, out var info)) {
         info.Status = DownloadStatus.Paused;
         info.Speed = 0;
         info.RemainingTime = null;
         OnDownloadUpdated?.Invoke(info);
      }
   }

   public void Resume(Guid id) {
      if (_downloads.TryGetValue(id, out var info)) {
         info.Status = DownloadStatus.Downloading;
         OnDownloadUpdated?.Invoke(info);
      }
   }

   public void Cancel(Guid id) {
      if (_downloads.TryGetValue(id, out var info)) {
         info.Status = DownloadStatus.Canceled;
         info.Speed = 0;
         info.RemainingTime = null;
         OnDownloadUpdated?.Invoke(info);
      }
   }

   public void Fail(Guid id, string errorMessage) {
      if (_downloads.TryGetValue(id, out var info)) {
         info.Status = DownloadStatus.Error;
         info.ErrorMessage = errorMessage;
         info.Speed = 0;
         info.RemainingTime = null;
         OnDownloadUpdated?.Invoke(info);
      }
   }

   public void RemoveDownload(Guid id) {
      if (_downloads.TryRemove(id, out var _)) {
         OnDownloadRemoved?.Invoke(id);
      }
   }
}