using MediaSphereCore.Plugins;
using MediaSphereCore.Services;

namespace MediaSphereCore.Testing;

public sealed class FakePluginService : IPluginService {
   public void SaveConfig(IPlugin plugin) { }
   public void LoadConfig(IPlugin plugin) { }
   public void ScheduleRecurring(IPlugin plugin, string taskId, TimeSpan interval, Func<CancellationToken, Task> task, bool executeImmediately = true) { }
   public void Unschedule(IPlugin plugin, string taskId) { }
}
