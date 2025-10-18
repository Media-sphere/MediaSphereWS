using System.Reflection;
using System.Text.Json;
using MediaSphereCore.Plugins;
using MediaSphereCore.Plugins.Debriders;
using MediaSphereCore.Plugins.Sources;

namespace MediaSphereWS.Services;

public class PluginInitializationService : IHostedService {
   private readonly IEnumerable<ISourcePlugin> _sourcePlugins;
   private readonly IEnumerable<IDebriderPlugin> _debriderPlugins;
   private readonly ILogger<PluginInitializationService> _logger;
   private readonly string _configsPath;

   public PluginInitializationService(
       IEnumerable<ISourcePlugin> sourcePlugins,
       IEnumerable<IDebriderPlugin> debriderPlugins,
       ILogger<PluginInitializationService> logger) {
      _sourcePlugins = sourcePlugins;
      _debriderPlugins = debriderPlugins;
      _logger = logger;
      _configsPath = Path.Combine(AppContext.BaseDirectory, "configs");
   }

   public async Task StartAsync(CancellationToken cancellationToken) {
      _logger.LogInformation("Plugin Initialization Service is starting.");
      Directory.CreateDirectory(_configsPath);

      IEnumerable<IPlugin> allPlugins = _debriderPlugins.Cast<IPlugin>().Concat(_sourcePlugins.Cast<IPlugin>());

      foreach (IPlugin plugin in allPlugins) {
         Type pluginType = plugin.GetType();
         Type? configurableInterface = pluginType.GetInterfaces().FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IConfigurablePlugin<>));

         if (configurableInterface != null) {
            string configPath = Path.Combine(_configsPath, $"{plugin.Name}.json");
            Type configType = configurableInterface.GetGenericArguments()[0];
            PropertyInfo? configProperty = pluginType.GetProperty("Config");

            if (!File.Exists(configPath)) {
               _logger.LogInformation("Configuration file not found for {PluginName}. Using default.", plugin.Name);
               // TODO : Sauvegarder la configuration par défaut
            } else {
               try {
                  string json = File.ReadAllText(configPath);
                  object? configObject = JsonSerializer.Deserialize(json, configType);
                  if (configObject != null) {
                     configProperty?.SetValue(plugin, configObject);
                  }
               } catch (Exception ex) {
                  _logger.LogError(ex, "Failed to load and set config for {PluginName}", plugin.Name);
               }
            }
         }

         if (plugin is IAsyncInitializable initializablePlugin) {
            try {
               _logger.LogInformation("Initializing plugin: {PluginName}", plugin.Name);
               await initializablePlugin.InitializeAsync();
            } catch (Exception ex) {
               _logger.LogError(ex, "Failed to initialize plugin {PluginName}", plugin.Name);
            }
         }
      }
   }

   public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

