using System.Text.Json;
using MediaSphereWS.Infrastructure.Storage;
using MediaSphereWS.Interfaces.Services;
using MediaSphereWS.Models;

namespace MediaSphereWS.Services;

[RegisterSingleton]
public class SettingsService : ISettingsService {
   private readonly ILogger<SettingsService> _logger;
   private static readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = true };
   private AppSettings _settings;

   public AppSettings Settings => _settings;

   public SettingsService(ILogger<SettingsService> logger) {
      _logger = logger;
      _settings = new AppSettings();
      LoadSettings();
   }

   public void LoadSettings() {
      try {
         if (File.Exists(AppPaths.ConfigFile)) {
            string json = File.ReadAllText(AppPaths.ConfigFile);
            _settings = JsonSerializer.Deserialize<AppSettings>(json, _jsonOptions) ?? new AppSettings();
         } else {
            _settings = new AppSettings();
            SaveSettings();
         }
      } catch (Exception ex) {
         _logger.LogError(ex, "Failed to load settings from {Path}", AppPaths.ConfigFile);
         _settings = new AppSettings();
      }
   }

   public void SaveSettings() {
      try {
         Directory.CreateDirectory(AppPaths.DataDir);
         string json = JsonSerializer.Serialize(_settings, _jsonOptions);
         File.WriteAllText(AppPaths.ConfigFile, json);
         _logger.LogInformation("Settings saved to {Path}", AppPaths.ConfigFile);
      } catch (Exception ex) {
         _logger.LogError(ex, "Failed to save settings to {Path}", AppPaths.ConfigFile);
      }
   }
}
