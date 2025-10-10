using System.Text.Json;
using MediaSphereCore.Plugins;
using MediaSphereCore.Plugins.Debriders;
using MediaSphereCore.Plugins.Sources;

namespace MediaSphereWS.Services;

public class PluginInitializationService : IHostedService {
   private readonly IServiceProvider _serviceProvider;
   private readonly ILogger<PluginInitializationService> _logger;
   private readonly string _configsPath;

   public PluginInitializationService(IServiceProvider serviceProvider, ILogger<PluginInitializationService> logger) {
      _serviceProvider = serviceProvider;
      _logger = logger;
      _configsPath = Path.Combine(AppContext.BaseDirectory, "configs");
   }

   public async Task StartAsync(CancellationToken cancellationToken) {
      _logger.LogInformation("Plugin Initialization Service is starting.");
      Directory.CreateDirectory(_configsPath);

      using IServiceScope scope = _serviceProvider.CreateScope();

      IEnumerable<object> allPlugins = scope.ServiceProvider.GetRequiredService<IEnumerable<IDebriderPlugin>>().Cast<object>()
          .Concat(scope.ServiceProvider.GetRequiredService<IEnumerable<ISourcePlugin>>().Cast<object>());

      foreach (object plugin in allPlugins) {
         // Trouver l'interface IConfigurablePlugin<T> pour ce plugin
         Type? configurableInterface = plugin.GetType().GetInterfaces()
             .FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IConfigurablePlugin<>));

         if (configurableInterface != null) {
            HandleConfiguration(plugin, configurableInterface);
         }

         if (plugin is IAsyncInitializable initializablePlugin) {
            try {
               _logger.LogInformation("Initializing plugin: {PluginName}", plugin.GetType().Name);
               await initializablePlugin.InitializeAsync();
            } catch (Exception ex) {
               _logger.LogError(ex, "Failed to initialize plugin {PluginName}", plugin.GetType().Name);
            }
         }
      }
   }

   private void HandleConfiguration(object plugin, Type configurableInterface) {
      Type pluginType = plugin.GetType();
      System.Reflection.PropertyInfo? nameProperty = pluginType.GetProperty("Name");
      string pluginName = nameProperty?.GetValue(plugin) as string ?? pluginType.Name;
      string configPath = Path.Combine(_configsPath, $"{pluginName}.json");

      Type configType = configurableInterface.GetGenericArguments()[0];
      object? configObject;

      if (!File.Exists(configPath)) {
         _logger.LogInformation("Configuration file not found for {PluginName}. Creating default.", pluginName);
         configObject = Activator.CreateInstance(configType);
         string json = JsonSerializer.Serialize(configObject, configType, new JsonSerializerOptions { WriteIndented = true });
         File.WriteAllText(configPath, json);
      } else {
         string json = File.ReadAllText(configPath);
         configObject = JsonSerializer.Deserialize(json, configType);
      }

      if (configObject != null) {
         System.Reflection.MethodInfo? updateMethod = pluginType.GetMethod("UpdateConfig");
         updateMethod?.Invoke(plugin, [configObject]);
      }
   }

   public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

