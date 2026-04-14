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

   /// <summary>
   /// Charge la configuration d'un plugin depuis le disque.
   /// </summary>
   /// <param name="plugin">Le plugin à charger.</param>
   void LoadConfig(IPlugin plugin);

   /// <summary>
   /// Schedules a recurring task for the plugin.
   /// </summary>
   /// <param name="plugin">The plugin owning the task.</param>
   /// <param name="taskId">Unique identifier for the task within the plugin.</param>
   /// <param name="interval">The time interval between executions.</param>
   /// <param name="task">The task to execute.</param>
   /// <param name="executeImmediately">If the task has to be executed immediately</param>
   void ScheduleRecurring(IPlugin plugin, string taskId, TimeSpan interval, Func<CancellationToken, Task> task, bool executeImmediately = true);

   /// <summary>
   /// Removes a scheduled task for the plugin.
   /// </summary>
   /// <param name="plugin">The plugin owning the task.</param>
   /// <param name="taskId">Unique identifier for the task.</param>
   void Unschedule(IPlugin plugin, string taskId);
}
