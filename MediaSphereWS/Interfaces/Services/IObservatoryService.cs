using MediaSphereWS.Models;

namespace MediaSphereWS.Interfaces.Services;

public interface IObservatoryService {
   Task<List<ProbeInfo>> GetAvailableProbesAsync();
   Task DownloadUpdateAsync(ProbeInfo probe, string version);
   void RestartServer();
}
