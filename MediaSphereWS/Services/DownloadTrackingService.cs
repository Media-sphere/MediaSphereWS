using MediaSphereWS.Models;
using MediaSphereWS.Infrastructure.Messaging;
using Microsoft.AspNetCore.SignalR;
using System.Collections.Concurrent;
using MediaSphereWS.Interfaces.Services;

namespace MediaSphereWS.Services;

[RegisterSingleton]
public class DownloadTrackingService(IHubContext<DownloadHub> hubContext) : IDownloadTrackingService {
   private readonly ConcurrentDictionary<Guid, DownloadProgressInfo> _downloads = new();
   private readonly IHubContext<DownloadHub> _hubContext = hubContext;

   public void AddOrUpdateDownload(DownloadProgressInfo info) {
      _downloads.AddOrUpdate(info.Id, info, (_, _) => info);
      _hubContext.Clients.All.SendAsync("DownloadUpdated", info);
   }

   public DownloadProgressInfo? GetDownload(Guid id) => _downloads.GetValueOrDefault(id);

   public IEnumerable<DownloadProgressInfo> GetAllDownloads() => _downloads.Values;

   public void RemoveDownload(Guid id) {
      if (_downloads.TryRemove(id, out var _)) {
         _hubContext.Clients.All.SendAsync("DownloadRemoved", id);
      }
   }
}