using MediaSphereCore.Services;
using System.Collections.Concurrent;

namespace MediaSphereWS.Services;

[RegisterSingleton]
public sealed class TaskSchedulerService(ILogger<TaskSchedulerService> logger) : IPluginTaskScheduler, IDisposable {
   private readonly ConcurrentDictionary<string, CancellationTokenSource> _tasks = new();
   private readonly ILogger<TaskSchedulerService> _logger = logger;

   public void ScheduleRecurring(string taskId, TimeSpan interval, Func<CancellationToken, Task> task, bool executeImmediately = true) {
      // Cancel existing task with same ID if any
      Unschedule(taskId);

      var cts = new CancellationTokenSource();
      _tasks[taskId] = cts;

      _logger.LogInformation("Scheduling recurring task {TaskId} with interval {Interval}", taskId, interval);

      _ = Task.Run(async () => {
         using var timer = new PeriodicTimer(interval);
         try {
            if (executeImmediately) {
               await task(cts.Token);
            }
            while (await timer.WaitForNextTickAsync(cts.Token)) {
               try {
                  await task(cts.Token);
               } catch (Exception ex) {
                  _logger.LogError(ex, "Error executing recurring task {TaskId}", taskId);
               }
            }
         } catch (OperationCanceledException) {
            _logger.LogDebug("Recurring task {TaskId} was cancelled", taskId);
         } catch (Exception ex) {
            _logger.LogError(ex, "Fatal error in recurring task runner for {TaskId}", taskId);
         }
      }, cts.Token);
   }

   public void Unschedule(string taskId) {
      if (_tasks.TryRemove(taskId, out CancellationTokenSource? cts)) {
         cts.Cancel();
         cts.Dispose();
         _logger.LogInformation("Unscheduled task {TaskId}", taskId);
      }
   }

   public void Dispose() {
      foreach (var taskId in _tasks.Keys) {
         Unschedule(taskId);
      }
   }
}
