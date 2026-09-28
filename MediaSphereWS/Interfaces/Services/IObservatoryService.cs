using MediaSphereWS.Models;

namespace MediaSphereWS.Interfaces.Services;

public interface IObservatoryService {
   Task<List<ProbeInfo>> GetAvailableProbesAsync();
   Task RefreshAlmanacAsync();
   Task DownloadUpdateAsync(ProbeInfo probe, string version);
   Task UninstallProbeAsync(ProbeInfo probe);
   Task CancelUninstallAsync(ProbeInfo probe);
   void RestartServer();
}
