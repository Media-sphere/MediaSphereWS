using System.Text.Json;
using MediaSphereCore.Plugins;
using MediaSphereCore.Services;

namespace MediaSphereWS.Services.Plugins;

[RegisterSingleton]
public class PluginService : IPluginService {
   private readonly string _configsPath;
   private readonly ILogger<PluginService> _logger;

   public PluginService(ILogger<PluginService> logger) {
      _configsPath = Path.Combine(AppContext.BaseDirectory, "Configs");
      _logger = logger;
      Directory.CreateDirectory(_configsPath);
   }

   public void SaveConfig(IPlugin plugin) {
      // Vérifie si le plugin est bien configurable
      if (plugin.GetType().GetInterfaces().All(i => !i.IsGenericType || i.GetGenericTypeDefinition() != typeof(IConfigurablePlugin<>))) {
         _logger.LogWarning("Attempted to save config for a non-configurable plugin: {PluginName}", plugin.Name);
         return;
      }

      string configPath = Path.Combine(_configsPath, $"{plugin.Name}.json");

      try {
         // Récupère la propriété "Config" via réflexion
         object? configObject = plugin.GetType().GetProperty("Config")?.GetValue(plugin);

         if (configObject != null) {
            string json = JsonSerializer.Serialize(configObject, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(configPath, json);
            _logger.LogInformation("Configuration saved for {PluginName}", plugin.Name);
         }
      } catch (Exception ex) {
         _logger.LogError(ex, "Failed to save config file for {PluginName}", plugin.Name);
      }
   }
}
