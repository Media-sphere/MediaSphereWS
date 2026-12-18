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
   /// Description du plugin.
   /// </summary>
   string? Description { get; }

   /// <summary>
   /// Version du plugin.
   /// </summary>
   string Version { get; }

   /// <summary>
   /// Indique si le plugin est prêt à être utilisé.
   /// </summary>
   bool IsReady { get; set; }

   /// <summary>
   /// Événement déclenché lorsque le statut du plugin change (ex: IsReady passe à true ou false).
   /// </summary>
   event Action<IPlugin>? OnStatusChanged {
      add { }
      remove { }
   }
}
