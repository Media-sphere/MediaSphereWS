using MediaSphereCore.Plugins;

namespace MediaSphereCore.Services;

/// <summary>
/// Implémentation factice du gestionnaire de plugin pour les tests et le développement de plugins.
/// </summary>
public class DummyPluginService : IPluginService {
   public void SaveConfig(IPlugin plugin) {
      Console.WriteLine("[FAKE] Plugin configuration saved");
   }

   public void LoadConfig(IPlugin plugin) {
      Console.WriteLine("[FAKE] Plugin configuration loaded");
   }

   public void ScheduleRecurring(IPlugin plugin, string taskId, TimeSpan interval, Func<CancellationToken, Task> task, bool executeImmediately = true) {
      Console.WriteLine($"[FAKE] Recurring task {taskId} scheduled for plugin {plugin.Name}");
   }

   public void Unschedule(IPlugin plugin, string taskId) {
      Console.WriteLine($"[FAKE] Task {taskId} unscheduled for plugin {plugin.Name}");
   }
}
