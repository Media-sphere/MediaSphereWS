using MediaSphereCore.Plugins;
using MediaSphereCore.Plugins.Debriders;
using MediaSphereCore.Plugins.Sources;
using MediaSphereCore.Services;

namespace MediaSphereWS.Services;

[RegisterHostedService]
public class PluginInitializationService(
    IEnumerable<ISourcePlugin> sourcePlugins,
    IEnumerable<IDebriderPlugin> debriderPlugins,
    IPluginService pluginService,
    ILogger<PluginInitializationService> logger) : BackgroundService {
   private readonly IEnumerable<ISourcePlugin> _sourcePlugins = sourcePlugins;
   private readonly IEnumerable<IDebriderPlugin> _debriderPlugins = debriderPlugins;
   private readonly IPluginService _pluginService = pluginService;
   private readonly ILogger<PluginInitializationService> _logger = logger;

   protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
      _logger.LogInformation("Plugin Initialization Service is starting.");

      IEnumerable<IPlugin> allPlugins = _debriderPlugins.Cast<IPlugin>().Concat(_sourcePlugins.Cast<IPlugin>());

      foreach (IPlugin plugin in allPlugins) {
         // Chargement de la config
         _pluginService.LoadConfig(plugin);
         // Puis initialisation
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
}
