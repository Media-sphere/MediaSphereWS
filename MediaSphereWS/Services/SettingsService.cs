using System.Text.Json;
using System.Text.Json.Nodes;
using MediaSphereWS.Interfaces.Services;
using MediaSphereWS.Models;

namespace MediaSphereWS.Services;

[RegisterSingleton]
public class SettingsService : ISettingsService {
   private readonly string _settingsPath;
   private readonly ILogger<SettingsService> _logger;
   private readonly IConfiguration _configuration;
   private AppSettings _settings;

   public AppSettings Settings => _settings;

   public SettingsService(ILogger<SettingsService> logger, IConfiguration configuration) {
      _logger = logger;
      _configuration = configuration;
      _settingsPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
      _settings = new AppSettings();
      LoadSettings();
   }

   public void LoadSettings() {
      try {
         // Load from native IConfiguration first
         var section = _configuration.GetSection(AppSettings.SectionName);
         if (section.Exists()) {
            _settings = section.Get<AppSettings>() ?? new AppSettings();
            
            // Deduplicate URLs to prevent issues with default values combined with loaded ones
            _settings.ObservatoryUrls = _settings.ObservatoryUrls
               .Where(url => !string.IsNullOrWhiteSpace(url))
               .Distinct()
               .ToList();
         }
      } catch (Exception ex) {
         _logger.LogError(ex, "Failed to load settings from configuration");
      }
   }

   public void SaveSettings() {
      try {
         string json = File.ReadAllText(_settingsPath);
         var root = JsonNode.Parse(json) ?? new JsonObject();

         // Serialize only our section
         var settingsJson = JsonSerializer.SerializeToNode(_settings);
         root[AppSettings.SectionName] = settingsJson;

         string output = root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
         File.WriteAllText(_settingsPath, output);
         _logger.LogDebug("Settings saved to {Path}", _settingsPath);
      } catch (Exception ex) {
         _logger.LogError(ex, "Failed to save settings to {Path}", _settingsPath);
      }
   }
}
