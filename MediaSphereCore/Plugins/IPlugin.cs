namespace MediaSphereCore.Plugins;

/// <summary>
/// Interface de base pour tous les plugins.
/// </summary>
public interface IPlugin {
    /// <summary>
    /// Nom unique du plugin, utilisé pour la configuration et l'identification.
    /// </summary>
    string Name { get; }

    /// <summary>
    /// Indique si le plugin est prêt à être utilisé.
    /// </summary>
    bool IsReady { get; }
}
