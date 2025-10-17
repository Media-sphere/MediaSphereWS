using MediaSphereCore.Plugins;

namespace MediaSphereCore.Services;

/// <summary>
/// Implémentation factice du gestionnaire de plugin pour les tests et le développement de plugins.
/// </summary>
public class DummyPluginService : IPluginService {
   public void SaveConfig(IPlugin plugin) {
      Console.WriteLine("[FAKE] Plugin configuration saved");
   }
}
