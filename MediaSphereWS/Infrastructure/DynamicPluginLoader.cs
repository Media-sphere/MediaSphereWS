using System.Reflection;
using System.IO.Compression;
using McMaster.NETCore.Plugins;
using MediaSphereCore.Plugins;
using MediaSphereCore.Plugins.Debriders;
using MediaSphereCore.Plugins.Sources;
using MediaSphereWS.Infrastructure.Storage;

namespace MediaSphereWS.Infrastructure;

public static class DynamicPluginLoader {
   // On doit garder les instances de PluginLoader en vie pour que leur AssemblyLoadContext reste actif
   private static readonly List<PluginLoader> _loaders = [];

   public static IServiceCollection AddDynamicPlugins(this IServiceCollection services) {
      using ILoggerFactory loggerFactory = LoggerFactory.Create(builder => builder.AddConsole());
      ILogger logger = loggerFactory.CreateLogger("DynamicPluginLoader");
      static string pluginsBase(string type) => Path.Combine(AppPaths.PluginsDir, type);
      
      logger.LogInformation("Processing plugin maintenance...");

      // 1. Nettoyage des désinstallations
      CleanupUninstalledPlugins(pluginsBase("Sources"), logger);
      CleanupUninstalledPlugins(pluginsBase("Debriders"), logger);

      // 2. Application des mises à jour
      ApplyPendingUpdates(pluginsBase("Sources"), logger);
      ApplyPendingUpdates(pluginsBase("Debriders"), logger);

      logger.LogInformation("Loading plugins...");

      // Chargement des Sources
      LoadAndRegisterPlugins<ISourcePlugin>(services, pluginsBase("Sources"), logger);
      // Chargement des Debriders
      LoadAndRegisterPlugins<IDebriderPlugin>(services, pluginsBase("Debriders"), logger);
      return services;
   }

   private static void CleanupUninstalledPlugins(string folderPath, ILogger logger) {
      if (!Directory.Exists(folderPath)) return;

      foreach (string pluginDir in Directory.GetDirectories(folderPath).Where(d => File.Exists(Path.Combine(d, ".uninstall")))) {
         try {
            logger.LogInformation("Cleaning up uninstalled plugin: {PluginName}", Path.GetFileName(pluginDir));
            Directory.Delete(pluginDir, true);
         } catch (Exception ex) {
            logger.LogError(ex, "Failed to delete {PluginDir}. It may be in use.", pluginDir);
         }
      }
   }

   private static void ApplyPendingUpdates(string folderPath, ILogger logger) {
      if (!Directory.Exists(folderPath)) return;

      foreach (string pluginDir in Directory.GetDirectories(folderPath)) {
         string[] zipFiles = Directory.GetFiles(pluginDir, "*.zip");
         foreach (string zipPath in zipFiles) {
            try {
               logger.LogInformation("Found pending update for {PluginName}. Extracting {ZipName}...", Path.GetFileName(pluginDir), Path.GetFileName(zipPath));
               
               using (ZipArchive archive = ZipFile.OpenRead(zipPath)) {
                  foreach (ZipArchiveEntry entry in archive.Entries) {
                     string destinationPath = Path.GetFullPath(Path.Combine(pluginDir, entry.FullName));
                     if (!destinationPath.StartsWith(Path.GetFullPath(pluginDir), StringComparison.OrdinalIgnoreCase)) {
                        continue;
                     }

                     if (string.IsNullOrEmpty(entry.Name)) {
                        Directory.CreateDirectory(destinationPath);
                     } else {
                        Directory.CreateDirectory(Path.GetDirectoryName(destinationPath)!);
                        entry.ExtractToFile(destinationPath, true);
                     }
                  }
               }

               File.Delete(zipPath);
               logger.LogInformation("Update applied successfully for {PluginName}.", Path.GetFileName(pluginDir));
            } catch (Exception ex) {
               logger.LogError(ex, "Failed to apply update for plugin at {PluginDir}", pluginDir);
            }
         }
      }
   }

   private static void LoadAndRegisterPlugins<TInterface>(IServiceCollection services, string folderPath, ILogger logger) where TInterface : class {
      if (!Directory.Exists(folderPath)) {
         Directory.CreateDirectory(folderPath);
         return;
      }

      foreach (string pluginDir in Directory.GetDirectories(folderPath)) {
         try {
            // Stratégie : On cherche le fichier de dépendances
            string? depsFile = Directory.GetFiles(pluginDir, "*.deps.json").FirstOrDefault();
            if (string.IsNullOrEmpty(depsFile)) {
               logger.LogWarning("No .deps.json found in {PluginDir}. Skipping plugin load.", pluginDir);
               continue;
            }
            string pluginLocation = depsFile.Replace(".deps.json",".dll");

            if (!File.Exists(pluginLocation)) {
               logger.LogWarning("Main DLL not found at {PluginLocation}. Skipping.", pluginLocation);
               continue;
            }

            logger.LogDebug("Loading plugin assembly from: {Path}", pluginLocation);

            // Configuration du loader
            PluginLoader loader = PluginLoader.CreateFromAssemblyFile(
                pluginLocation,
                sharedTypes: [
                    typeof(TInterface),
                    typeof(ILogger),
                    typeof(IServiceCollection),
                    typeof(IPlugin),
                ],
                config => {
                   config.PreferSharedTypes = true;
                   // Désactivé pour éviter que le contexte ne soit marqué comme déchargeable prématurément
                   config.IsUnloadable = false;
                });
            _loaders.Add(loader);

            // Chargement de l'assembly
            Assembly assembly = loader.LoadDefaultAssembly();

            // Recherche du type concret qui implémente l'interface
            Type? pluginType = assembly.GetTypes()
               .FirstOrDefault(t => typeof(TInterface).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract);

            if (pluginType is not null) {
               services.AddSingleton(pluginType);
               services.AddSingleton(typeof(TInterface), sp => sp.GetRequiredService(pluginType));
               services.AddSingleton(typeof(IPlugin), sp => sp.GetRequiredService(pluginType));
               logger.LogInformation("Registered {InterfaceName}: {PluginType} from {DllName}", typeof(TInterface).Name, pluginType.Name, Path.GetFileName(pluginLocation));
            } else {
               logger.LogWarning("No implementation of {InterfaceName} found in {DllName}.", typeof(TInterface).Name, Path.GetFileName(pluginLocation));
            }
         } catch (Exception ex) {
            logger.LogError(ex, "Error loading plugin from {PluginDir}", pluginDir);
         }
      }
   }
}
