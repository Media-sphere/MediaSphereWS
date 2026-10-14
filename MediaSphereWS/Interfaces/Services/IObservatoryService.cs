using MediaSphereWS.Models;

namespace MediaSphereWS.Interfaces.Services;

public interface IObservatoryService {
   int AvailableUpdatesCount { get; }
   event Action? OnAlmanacUpdated;
   Task<List<ProbeInfo>> GetAvailableProbesAsync();
   Task RefreshAlmanacAsync(CancellationToken ct);
   Task DownloadUpdateAsync(ProbeInfo probe, string version);
   Task UninstallProbeAsync(ProbeInfo probe);
   Task CancelPendingActionAsync(ProbeInfo probe);
   void RestartServer();
}
