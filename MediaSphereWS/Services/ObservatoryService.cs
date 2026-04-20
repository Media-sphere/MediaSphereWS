using MediaSphereWS.Models;
using MediaSphereCore.Plugins.Sources;
using MediaSphereCore.Plugins.Debriders;
using MediaSphereCore.Plugins;
using System.Text.Json;
using MediaSphereWS.Interfaces.Services;

namespace MediaSphereWS.Services;

[RegisterSingleton]
public class ObservatoryService : IObservatoryService {
   private readonly ILogger<ObservatoryService> _logger;
   private readonly ISettingsService _settingsService;
   private readonly IHttpClientFactory _httpClientFactory;
   private readonly IEnumerable<ISourcePlugin> _sourcePlugins;
   private readonly IEnumerable<IDebriderPlugin> _debriderPlugins;
   private readonly IHostApplicationLifetime _appLifetime;

   private List<ProbeInfo> _cachedProbes = [];
   private readonly SemaphoreSlim _lock = new(1, 1);

   public ObservatoryService(
       ILogger<ObservatoryService> logger,
       ISettingsService settingsService,
       IHttpClientFactory httpClientFactory,
       IEnumerable<ISourcePlugin> sourcePlugins,
       IEnumerable<IDebriderPlugin> debriderPlugins,
       IHostApplicationLifetime appLifetime,
       ITaskScheduler taskScheduler) {
      _logger = logger;
      _settingsService = settingsService;
      _httpClientFactory = httpClientFactory;
      _sourcePlugins = sourcePlugins;
      _debriderPlugins = debriderPlugins;
      _appLifetime = appLifetime;

      // Planification de la mise à jour horaire
      taskScheduler.ScheduleRecurring("Observatory", "AlmanacRefresh", TimeSpan.FromHours(1), async (ct) => {
         await RefreshAlmanacAsync();
      });
   }

   public void RestartServer() => _appLifetime.StopApplication();

   public async Task<List<ProbeInfo>> GetAvailableProbesAsync() {
      if (_cachedProbes.Count == 0) {
         await RefreshAlmanacAsync();
      }
      return _cachedProbes;
   }

   public async Task RefreshAlmanacAsync() {
      await _lock.WaitAsync();
      try {
         var remoteProbes = await FetchAllRemoteProbesAsync();
         _cachedProbes = SyncProbesWithLocalState(remoteProbes);
      } finally {
         _lock.Release();
      }
   }

   private async Task<List<ProbeInfo>> FetchAllRemoteProbesAsync() {
      var allProbes = new List<ProbeInfo>();
      using var client = _httpClientFactory.CreateClient();

      var serverVersion = typeof(ObservatoryService).Assembly.GetName().Version;
      string serverVersionStr = serverVersion != null ? $"{serverVersion.Major}.{serverVersion.Minor}.{serverVersion.Build}" : "0.0.0";

      foreach (var url in _settingsService.Settings.ObservatoryUrls.Distinct()) {
         try {
            var response = await client.GetAsync(url);
            if (!response.IsSuccessStatusCode) continue;

            var probes = JsonSerializer.Deserialize<List<ProbeInfo>>(
                await response.Content.ReadAsStringAsync(),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            if (probes is null) continue;

            string baseUrl = url.Replace("/almanac.json", "");
            foreach (var probe in probes) {
               // Avoid adding the same probe ID multiple times (from different almanacs)
               if (allProbes.Any(p => p.Id == probe.Id)) continue;

               probe.ServerVersion = serverVersionStr;
               probe.LogoUrl = $"{baseUrl}/probes/{probe.Type}/{probe.Id}/logo.png";
               foreach (var v in probe.Versions) {
                  v.DownloadUrl = $"{baseUrl}/probes/{probe.Type}/{probe.Id}/{v.Version}/{probe.Id}.zip";
               }
               allProbes.Add(probe);
            }
         } catch (Exception ex) {
            _logger.LogError(ex, "Error fetching almanac from {Url}", url);
         }
      }
      return allProbes;
   }

   private List<ProbeInfo> SyncProbesWithLocalState(List<ProbeInfo> probes) {
      IEnumerable<IPlugin> loadedPlugins = _sourcePlugins.Cast<IPlugin>().Concat(_debriderPlugins.Cast<IPlugin>());

      foreach (var probe in probes) {
         // 1. Récupération des plugins installés
         IPlugin? installed = loadedPlugins.FirstOrDefault(p => p.GetType().Assembly.GetName().Name == probe.Id);
         if (installed is not null) {
            probe.IsInstalled = true;
            probe.IsReady = installed.IsReady;
            if (Version.TryParse(installed.Version, out var v)) {
               probe.InstalledVersion = $"{v.Major}.{v.Minor}.{v.Build}";
            }
         }

         // 2. Récupération des états
         string pluginDir = Path.Combine(AppContext.BaseDirectory, "Plugins", probe.Type, probe.Id);
         if (Directory.Exists(pluginDir)) {
            if (File.Exists(Path.Combine(pluginDir, ".uninstall"))) {
               probe.IsRestartPending = true;
               probe.PendingAction = ProbePendingAction.Uninstall;
            } else if (Directory.GetFiles(pluginDir, "*.zip").Length != 0) {
               probe.IsRestartPending = true;
               probe.PendingAction = probe.IsInstalled ? ProbePendingAction.Update : ProbePendingAction.Install;
            } else if (installed is null) {
               // Le répertoire existe, pas de mise à jour/désinstallation en cours, mais le plugin n'est pas chargé
               probe.IsInstalled = true;
               probe.LoadError = true;
            }
         }
      }
      return probes;
   }

   public async Task UninstallProbeAsync(ProbeInfo probe) {
      string targetDir = Path.Combine(AppContext.BaseDirectory, "Plugins", probe.Type, probe.Id);
      if (!Directory.Exists(targetDir)) return;

      await File.WriteAllTextAsync(Path.Combine(targetDir, ".uninstall"), "mark");

      probe.IsRestartPending = true;
      probe.PendingAction = ProbePendingAction.Uninstall;
   }

   public async Task CancelUninstallAsync(ProbeInfo probe) {
      string path = Path.Combine(AppContext.BaseDirectory, "Plugins", probe.Type, probe.Id, ".uninstall");
      if (File.Exists(path)) File.Delete(path);

      probe.IsRestartPending = false;
      probe.PendingAction = ProbePendingAction.None;
   }

   public async Task DownloadUpdateAsync(ProbeInfo probe, string version) {
      var vInfo = probe.Versions.FirstOrDefault(v => v.Version == version) ??
         throw new InvalidOperationException("Version not found");
      string targetDir = Path.Combine(AppContext.BaseDirectory, "Plugins", probe.Type, probe.Id);
      Directory.CreateDirectory(targetDir);

      using var client = _httpClientFactory.CreateClient();
      var data = await client.GetByteArrayAsync(vInfo.DownloadUrl);
      await File.WriteAllBytesAsync(Path.Combine(targetDir, $"{probe.Id}.zip"), data);

      probe.IsRestartPending = true;
      probe.PendingAction = probe.IsInstalled ? ProbePendingAction.Update : ProbePendingAction.Install;
   }
}
