using MediaSphereCore.Plugins;

namespace MediaSphereCore.Services;

/// <summary>
/// Fournit des services de l'hôte aux plugins en cours d'exécution.
/// </summary>
public interface IPluginService {
    /// <summary>
    /// Demande au serveur de sauvegarder la configuration actuelle d'un plugin.
    /// </summary>
    /// <param name="plugin">Le plugin à sauvegarder.</param>
    void SaveConfig(IPlugin plugin);
}
