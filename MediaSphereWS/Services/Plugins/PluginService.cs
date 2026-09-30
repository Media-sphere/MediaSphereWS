using MediaSphereCore.Plugins;
using MediaSphereCore.Services;
using MediaSphereWS.Interfaces.Services;

namespace MediaSphereWS.Services.Plugins;

[RegisterSingleton]
public class PluginService(
    ITaskScheduler taskScheduler,
    IPluginConfigService configService) : IPluginService {
   private readonly ITaskScheduler _taskScheduler = taskScheduler;
   private readonly IPluginConfigService _configService = configService;

   public void SaveConfig(IPlugin plugin) => _configService.SaveConfig(plugin);

   public void LoadConfig(IPlugin plugin) => _configService.LoadConfig(plugin);

   public void ScheduleRecurring(IPlugin plugin, string taskId, TimeSpan interval, Func<CancellationToken, Task> task, bool executeImmediately = true) {
      _taskScheduler.ScheduleRecurring(plugin.Name, taskId, interval, task, executeImmediately);
   }

   public void Unschedule(IPlugin plugin, string taskId) {
      _taskScheduler.Unschedule(plugin.Name, taskId);
   }
}
