using MediaSphereWS.Models;
using MediaSphereWS.Infrastructure.Messaging;
using Microsoft.AspNetCore.SignalR;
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

   public void RemoveDownload(Guid id) {
      if (_downloads.TryRemove(id, out var _)) {
         OnDownloadRemoved?.Invoke(id);
      }
   }
}