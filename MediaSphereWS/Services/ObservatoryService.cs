using MediaSphereWS.Models;
using MediaSphereCore.Plugins;
using System.Text.Json;
using MediaSphereWS.Infrastructure.Storage;
using MediaSphereWS.Interfaces.Services;

namespace MediaSphereWS.Services;

[RegisterSingleton]
public class ObservatoryService : IObservatoryService {
   private readonly ILogger<ObservatoryService> _logger;
   private readonly ISettingsService _settingsService;
   private readonly IHttpClientFactory _httpClientFactory;
   private readonly IEnumerable<IPlugin> _plugins;
   private readonly IHostApplicationLifetime _appLifetime;

   public int AvailableUpdatesCount { get; private set; }
   public event Action? OnAlmanacUpdated;

   private List<ProbeInfo> _cachedRemoteProbes = [];
   private readonly SemaphoreSlim _lock = new(1, 1);

   public ObservatoryService(
       ILogger<ObservatoryService> logger,
       ISettingsService settingsService,
       IHttpClientFactory httpClientFactory,
       IEnumerable<IPlugin> plugins,
       IHostApplicationLifetime appLifetime,
       ITaskScheduler taskScheduler) {
      _logger = logger;
      _settingsService = settingsService;
      _httpClientFactory = httpClientFactory;
      _plugins = plugins;
      _appLifetime = appLifetime;

      // Planification de la mise à jour horaire (exécuté immédiatement à l'instanciation)
      taskScheduler.ScheduleRecurring("Observatory", "AlmanacRefresh", TimeSpan.FromHours(1), RefreshAlmanacAsync);
   }

   public void RestartServer() => _appLifetime.StopApplication();

   public async Task<List<ProbeInfo>> GetAvailableProbesAsync() {
      if (_cachedRemoteProbes.Count == 0) {
         await RefreshAlmanacAsync(_appLifetime.ApplicationStopping);
      }
      return SyncProbesWithLocalState(_cachedRemoteProbes);
   }

   public async Task RefreshAlmanacAsync(CancellationToken ct) {
      await _lock.WaitAsync(ct);
      try {
         _cachedRemoteProbes = await FetchAllRemoteProbesAsync(ct);
         List<ProbeInfo> synced = SyncProbesWithLocalState(_cachedRemoteProbes);
         AvailableUpdatesCount = synced.Count(p => p.IsInstalled && p.HasUpdate);

         foreach (var probe in synced.Where(p => p.IsInstalled)) {
            if (probe.HasUpdate) {
               _logger.LogInformation("Update available for probe '{ProbeName}': v{InstalledVersion} -> v{NewVersion}",
                  probe.Name, probe.InstalledVersion, probe.LatestCompatibleVersion?.Version);
            }
            if (probe.IsPluginDeprecated) {
               _logger.LogWarning("Installed probe '{ProbeName}' (v{InstalledVersion}) is deprecated and no longer maintained!",
                  probe.Name, probe.InstalledVersion);
            } else if (probe.IsInstalledVersionDeprecated) {
               _logger.LogWarning("Installed version v{InstalledVersion} of probe '{ProbeName}' is deprecated!",
                  probe.InstalledVersion, probe.Name);
            }
         }

         _logger.LogInformation("Almanac refresh complete. Total probes: {Total}, Installed: {Installed}, Updates available: {Updates}",
            synced.Count, synced.Count(p => p.IsInstalled), AvailableUpdatesCount);
      } finally {
         _lock.Release();
      }

      OnAlmanacUpdated?.Invoke();
   }

   private async Task<List<ProbeInfo>> FetchAllRemoteProbesAsync(CancellationToken ct) {
      List<ProbeInfo> allProbes = [];
      using HttpClient client = _httpClientFactory.CreateClient();

      var serverVersion = typeof(ObservatoryService).Assembly.GetName().Version;
      string serverVersionStr = serverVersion != null ? $"{serverVersion.Major}.{serverVersion.Minor}.{serverVersion.Build}" : "0.0.0";

      foreach (var url in _settingsService.Settings.ObservatoryUrls.Distinct()) {
         try {
            var response = await client.GetAsync(url, ct);
            if (!response.IsSuccessStatusCode) continue;

            List<ProbeInfo>? probes = JsonSerializer.Deserialize<List<ProbeInfo>>(
                await response.Content.ReadAsStringAsync(ct),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            if (probes is null) continue;

            string baseUrl = url.Replace("/almanac.json", "");
            foreach (ProbeInfo probe in probes) {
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

   private static string FormatVersion(string? rawVersion) {
      if (string.IsNullOrWhiteSpace(rawVersion)) return "0.0.0";
      if (Version.TryParse(rawVersion, out var v)) {
         int build = v.Build >= 0 ? v.Build : 0;
         return $"{v.Major}.{v.Minor}.{build}";
      }
      return rawVersion.Trim();
   }

   private List<ProbeInfo> SyncProbesWithLocalState(List<ProbeInfo> probes) {
      IEnumerable<IPlugin> loadedPlugins = _plugins;

      foreach (var probe in probes) {
         // Réinitialisation des états dynamiques pour une projection propre
         probe.IsInstalled = false;
         probe.IsReady = false;
         probe.CanRestart = false;
         probe.InstalledVersion = string.Empty;
         probe.IsRestartPending = false;
         probe.PendingAction = ProbePendingAction.None;
         probe.LoadError = false;

         // 1. Récupération des plugins installés
         IPlugin? installed = loadedPlugins.FirstOrDefault(p =>
            string.Equals(p.GetType().Assembly.GetName().Name, probe.Id, StringComparison.OrdinalIgnoreCase));
         if (installed is not null) {
            probe.IsInstalled = true;
            probe.IsReady = installed.IsReady;
            probe.CanRestart = installed is IAsyncInitializable;
            probe.InstalledVersion = FormatVersion(installed.Version);
         }

         // 2. Récupération des états
         string pluginDir = Path.Combine(AppPaths.PluginsDir, probe.Type, probe.Id);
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

      AvailableUpdatesCount = probes.Count(p => p.IsInstalled && p.HasUpdate);
      return probes;
   }

   public async Task UninstallProbeAsync(ProbeInfo probe) {
      string targetDir = Path.Combine(AppPaths.PluginsDir, probe.Type, probe.Id);
      if (!Directory.Exists(targetDir)) return;

      await File.WriteAllTextAsync(Path.Combine(targetDir, ".uninstall"), "mark", _appLifetime.ApplicationStopping);

      probe.IsRestartPending = true;
      probe.PendingAction = ProbePendingAction.Uninstall;
   }

   public async Task CancelPendingActionAsync(ProbeInfo probe) {
      string targetDir = Path.Combine(AppPaths.PluginsDir, probe.Type, probe.Id);
      if (Directory.Exists(targetDir)) {
         string uninstallMarker = Path.Combine(targetDir, ".uninstall");
         if (File.Exists(uninstallMarker)) {
            File.Delete(uninstallMarker);
         }

         foreach (string zip in Directory.GetFiles(targetDir, "*.zip")) {
            try {
               File.Delete(zip);
            } catch (Exception ex) {
               _logger.LogWarning(ex, "Failed to delete pending update zip {Zip}", zip);
            }
         }

         if (!probe.IsInstalled && Directory.GetFileSystemEntries(targetDir).Length == 0) {
            try {
               Directory.Delete(targetDir);
            } catch { /* ignore */ }
         }
      }

      probe.IsRestartPending = false;
      probe.PendingAction = ProbePendingAction.None;
   }

   public async Task DownloadUpdateAsync(ProbeInfo probe, string version) {
      var vInfo = probe.Versions.FirstOrDefault(v => v.Version == version) ??
         throw new InvalidOperationException("Version not found");
      string targetDir = Path.Combine(AppPaths.PluginsDir, probe.Type, probe.Id);
      Directory.CreateDirectory(targetDir);

      string uninstallMarker = Path.Combine(targetDir, ".uninstall");
      if (File.Exists(uninstallMarker)) {
         File.Delete(uninstallMarker);
      }

      using HttpClient client = _httpClientFactory.CreateClient();
      byte[] data = await client.GetByteArrayAsync(vInfo.DownloadUrl, _appLifetime.ApplicationStopping);
      await File.WriteAllBytesAsync(Path.Combine(targetDir, $"{probe.Id}.zip"), data, _appLifetime.ApplicationStopping);

      probe.IsRestartPending = true;
      probe.PendingAction = probe.IsInstalled ? ProbePendingAction.Update : ProbePendingAction.Install;
   }
}
