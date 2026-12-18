using MediaSphereCore.Plugins;
using MediaSphereCore.Services;
using MediaSphereWS.Interfaces.Services;

namespace MediaSphereWS.Services;

[RegisterSingleton]
public class PluginLifecycleService : IPluginLifecycleService {
   private readonly IPluginConfigService _configService;
   private readonly IEnumerable<IPlugin> _plugins;
   private readonly ILogger<PluginLifecycleService> _logger;

   public event Action<IPlugin>? OnPluginStatusChanged;

   public PluginLifecycleService(
       IPluginConfigService configService,
       IEnumerable<IPlugin> plugins,
       ILogger<PluginLifecycleService> logger) {
      _configService = configService;
      _plugins = plugins;
      _logger = logger;

      // Abonnement aux changements d'état (IsReady) des plugins
      foreach (IPlugin plugin in _plugins) {
         plugin.OnStatusChanged += p => NotifyPluginStatusChanged(p);
      }

      // Lancement de l'initialisation de tous les plugins en tâche de fond au démarrage
      _ = InitializeAllPluginsAsync();
   }

   public void NotifyPluginStatusChanged(IPlugin plugin) {
      OnPluginStatusChanged?.Invoke(plugin);
   }

   public async Task InitializeAllPluginsAsync() {
      _logger.LogInformation("Starting background initialization of all plugins...");
      foreach (IPlugin plugin in _plugins) {
         await InitializePluginAsync(plugin);
      }
      _logger.LogInformation("All plugins initialization completed.");
   }

   public async Task InitializePluginAsync(IPlugin plugin) {
      _configService.LoadConfig(plugin);

      if (plugin is IAsyncInitializable initializablePlugin) {
         try {
            _logger.LogInformation("Initializing plugin: {PluginName}", plugin.Name);
            await initializablePlugin.InitializeAsync();
         } catch (Exception ex) {
            _logger.LogError(ex, "Failed to initialize plugin {PluginName}", plugin.Name);
         }
      }
   }

   public async Task RestartPluginAsync(IPlugin plugin) {
      if (plugin is not IAsyncInitializable initializable) {
         _logger.LogDebug("Plugin {PluginName} does not implement IAsyncInitializable, skipping restart.", plugin.Name);
         return;
      }

      _logger.LogInformation("Restarting plugin: {PluginName}", plugin.Name);
      _configService.LoadConfig(plugin);
      try {
         await initializable.RestartAsync();
      } catch (Exception ex) {
         _logger.LogError(ex, "Failed to restart plugin {PluginName}", plugin.Name);
      }
      NotifyPluginStatusChanged(plugin);
   }

   public async Task<bool> RestartPluginAsync(string pluginId) {
      var plugin = _plugins.FirstOrDefault(p =>
         string.Equals(p.GetType().Assembly.GetName().Name, pluginId, StringComparison.OrdinalIgnoreCase) ||
         string.Equals(p.Name, pluginId, StringComparison.OrdinalIgnoreCase));

      if (plugin == null) {
         _logger.LogWarning("Plugin not found for restart: {PluginId}", pluginId);
         return false;
      }

      await RestartPluginAsync(plugin);
      return true;
   }
}
