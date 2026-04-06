using MediaSphereWS.Models;
using MediaSphereCore.Plugins.Sources;
using MediaSphereCore.Plugins.Debriders;
using MediaSphereCore.Plugins;
using System.Text.Json;
using MediaSphereWS.Interfaces.Services;

namespace MediaSphereWS.Services;

[RegisterSingleton]
public class ObservatoryService(
    ILogger<ObservatoryService> logger,
    ISettingsService settingsService,
    IHttpClientFactory httpClientFactory,
    IEnumerable<ISourcePlugin> sourcePlugins,
    IEnumerable<IDebriderPlugin> debriderPlugins,
    IHostApplicationLifetime appLifetime) : IObservatoryService {
   private readonly ILogger<ObservatoryService> _logger = logger;
   private readonly ISettingsService _settingsService = settingsService;
   private readonly IHttpClientFactory _httpClientFactory = httpClientFactory;
   private readonly IEnumerable<ISourcePlugin> _sourcePlugins = sourcePlugins;
   private readonly IEnumerable<IDebriderPlugin> _debriderPlugins = debriderPlugins;
   private readonly IHostApplicationLifetime _appLifetime = appLifetime;

   public void RestartServer() {
      _logger.LogWarning("Shutdown requested via Observatory. Application will stop now.");
      _appLifetime.StopApplication();
   }

   public async Task<List<ProbeInfo>> GetAvailableProbesAsync() {
      var allAvailableProbes = new List<ProbeInfo>();
      using var client = _httpClientFactory.CreateClient();

      foreach (var observatoryUrl in _settingsService.Settings.ObservatoryUrls) {
         try {
            var response = await client.GetAsync(observatoryUrl);
            if (!response.IsSuccessStatusCode) continue;

            string json = await response.Content.ReadAsStringAsync();
            List<ProbeInfo>? probes = JsonSerializer.Deserialize<List<ProbeInfo>>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            if (probes is null || probes.Count == 0) continue;
            string baseUrl = observatoryUrl.Replace("/almanac.json", "");

            foreach (ProbeInfo? probe in probes) {
               // Implicitly derive URLs
               probe.LogoUrl = $"{baseUrl}/probes/{probe.Type}/{probe.Id}/logo.png";
               foreach (var v in probe.Versions) {
                  v.DownloadUrl = $"{baseUrl}/probes/{probe.Type}/{probe.Id}/{v.Version}/{probe.Id}.zip";
               }

               // Mark installation status
               IPlugin? installed = GetAllLoadedPlugins().FirstOrDefault(p => p.GetType().Name == probe.Id);
               if (installed is not null) {
                  probe.IsInstalled = true;
                  probe.InstalledVersion = installed.Version;
               }

               allAvailableProbes.Add(probe);
            }
         } catch (Exception ex) {
            _logger.LogError(ex, "Failed to fetch almanac from {Url}", observatoryUrl);
         }
      }

      return allAvailableProbes;
   }

   public async Task DownloadUpdateAsync(ProbeInfo probe, string version) {
      ProbeVersion? versionInfo = probe.Versions.FirstOrDefault(v => v.Version == version) ??
         throw new InvalidOperationException("Version not found in almanac.");
      string targetDir = Path.Combine(AppContext.BaseDirectory, "Plugins", probe.Type, probe.Id);
      Directory.CreateDirectory(targetDir);

      string zipPath = Path.Combine(targetDir, $"{probe.Id}.zip");

      _logger.LogInformation("Downloading update for {ProbeId} v{Version} to {ZipPath}", probe.Id, version, zipPath);

      using HttpClient client = _httpClientFactory.CreateClient();
      byte[] data = await client.GetByteArrayAsync(versionInfo.DownloadUrl);
      await File.WriteAllBytesAsync(zipPath, data);

      _logger.LogInformation("Update for {ProbeId} downloaded successfully. Restart required to apply.", probe.Id);
   }

   private IEnumerable<IPlugin> GetAllLoadedPlugins() {
      return _sourcePlugins.Cast<IPlugin>().Concat(_debriderPlugins.Cast<IPlugin>());
   }
}
