namespace MediaSphereCore.Plugins;

public interface IConfigurablePlugin<TConfig> where TConfig : new() {
    string Name { get; }
    TConfig Config { get; }

    /// <summary>
    /// Indique si le plugin est correctement configuré et prêt à être utilisé.
    /// </summary>
    bool IsReady { get; }

    /// <summary>
    /// Met à jour la configuration du plugin. Appelé par le serveur au démarrage.
    /// </summary>
    /// <param name="config">L'objet de configuration chargé par le serveur.</param>
    void UpdateConfig(TConfig config);
}
