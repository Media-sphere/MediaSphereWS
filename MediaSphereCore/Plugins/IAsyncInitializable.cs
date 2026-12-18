namespace MediaSphereCore.Plugins;

/// <summary>
/// Interface pour les plugins qui nécessitent une initialisation asynchrone au démarrage.
/// </summary>
public interface IAsyncInitializable : IPlugin {
   Task InitializeAsync();

   async Task RestartAsync() {
      IsReady = false;
      await InitializeAsync();
   }
}
