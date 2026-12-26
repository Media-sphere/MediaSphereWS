using System.Text.Json;
using MediaSphereCore.Plugins;
using MediaSphereCore.Services;
using MediaSphereWS.Infrastructure.Storage;

namespace MediaSphereWS.Services.Plugins;

[RegisterSingleton]
public class PluginConfigService(ILogger<PluginConfigService> logger) : IPluginConfigService {
   private readonly ILogger<PluginConfigService> _logger = logger;
   private readonly string _configsPath = AppPaths.ConfigsDir;
   private static readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = true };

   public void SaveConfig(IPlugin plugin) {
      Type pluginType = plugin.GetType();
      Type? configurableInterface = pluginType.GetInterfaces().FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IConfigurablePlugin<>));

      if (configurableInterface is null) {
         _logger.LogWarning("Attempted to save config for a non-configurable plugin: {PluginName}", plugin.Name);
         return;
      }

      try {
         object? configObject = pluginType.GetProperty("Config")?.GetValue(plugin);
         if (configObject is not null) {
            Directory.CreateDirectory(_configsPath);
            string path = Path.Combine(_configsPath, $"{plugin.Name}.json");
            string json = JsonSerializer.Serialize(configObject, _jsonOptions);
            File.WriteAllText(path, json);
            _logger.LogInformation("Configuration saved for {PluginName}", plugin.Name);
         }
      } catch (Exception ex) {
         _logger.LogError(ex, "Failed to save configuration for {PluginName}", plugin.Name);
      }
   }

   public void LoadConfig(IPlugin plugin) {
      Type pluginType = plugin.GetType();
      Type? configurableInterface = pluginType.GetInterfaces().FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IConfigurablePlugin<>));

      if (configurableInterface is null) return;

      string path = Path.Combine(_configsPath, $"{plugin.Name}.json");
      if (!File.Exists(path)) {
         _logger.LogWarning("Configuration file not found for {PluginName}. Using default.", plugin.Name);
         return;
      }

      try {
         Type configType = configurableInterface.GetGenericArguments()[0];
         string json = File.ReadAllText(path);
         object? configObject = JsonSerializer.Deserialize(json, configType);
         if (configObject != null) {
            pluginType.GetProperty("Config")?.SetValue(plugin, configObject);
            _logger.LogInformation("Configuration loaded for {PluginName}", plugin.Name);
         }
      } catch (Exception ex) {
         _logger.LogError(ex, "Failed to load configuration for {PluginName}", plugin.Name);
      }
   }
}
