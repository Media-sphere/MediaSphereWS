using MediaSphereCore.Plugins;

namespace MediaSphereCore.Services;

/// <summary>
/// Service responsable de la persistance et du chargement des configurations des plugins.
/// </summary>
public interface IPluginConfigService {
   /// <summary>
   /// Sauvegarde la configuration actuelle d'un plugin sur disque.
   /// </summary>
   /// <param name="plugin">Le plugin à sauvegarder.</param>
   void SaveConfig(IPlugin plugin);

   /// <summary>
   /// Charge la configuration d'un plugin depuis le disque.
   /// </summary>
   /// <param name="plugin">Le plugin à charger.</param>
   void LoadConfig(IPlugin plugin);
}
