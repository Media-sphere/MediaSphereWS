using MediaSphereCore.Services;

namespace MediaSphereCore.Plugins;

/// <summary>
/// Interface pour les plugins qui nécessitent une initialisation asynchrone au démarrage.
/// </summary>
public interface IAsyncInitializable {
   Task InitializeAsync();
}
