using MediaSphereWS.Interfaces.Services;
using System.Collections.Concurrent;

namespace MediaSphereWS.Services;

[RegisterSingleton]
public sealed class TaskSchedulerService(ILogger<TaskSchedulerService> logger) : ITaskScheduler, IAsyncDisposable {
   private readonly ConcurrentDictionary<(string Source, string TaskId), (CancellationTokenSource Cts, Task Task)> _tasks = new();
   private readonly ILogger<TaskSchedulerService> _logger = logger;
   private bool _isDisposed;

   public void ScheduleRecurring(string source, string taskId, TimeSpan interval, Func<CancellationToken, Task> task, bool executeImmediately = true) {
      if (_isDisposed) return;

      // Cancel existing task with same ID and source if any
      Unschedule(source, taskId);

      var cts = new CancellationTokenSource();
      _logger.LogInformation("Scheduling recurring task {TaskId} for source {Source} with interval {Interval}", taskId, source, interval);

      var runningTask = Task.Run(async () => {
         using var timer = new PeriodicTimer(interval);
         try {
            if (executeImmediately) {
               await task(cts.Token);
            }
            while (await timer.WaitForNextTickAsync(cts.Token)) {
               try {
                  await task(cts.Token);
               } catch (Exception ex) {
                  _logger.LogError(ex, "Error executing recurring task {TaskId} for source {Source}", taskId, source);
               }
            }
         } catch (OperationCanceledException) {
            _logger.LogDebug("Recurring task {TaskId} for source {Source} was cancelled", taskId, source);
         } catch (Exception ex) {
            _logger.LogError(ex, "Fatal error in recurring task runner for {TaskId} (source: {Source})", taskId, source);
         }
      }, cts.Token);

      _tasks[(source, taskId)] = (cts, runningTask);
   }

   public void Unschedule(string source, string taskId) {
      if (_tasks.TryRemove((source, taskId), out var entry)) {
         entry.Cts.Cancel();
         entry.Cts.Dispose();
         _logger.LogInformation("Unscheduled task {TaskId} for source {Source}", taskId, source);
      }
   }

   public void UnscheduleAll(string source) {
      var tasksToUnschedule = _tasks.Keys.Where(k => k.Source == source).ToList();
      foreach (var (Source, TaskId) in tasksToUnschedule) {
         Unschedule(Source, TaskId);
      }
   }

   public async ValueTask DisposeAsync() {
      if (_isDisposed) return;
      _isDisposed = true;

      _logger.LogInformation("Disposing TaskSchedulerService, stopping all tasks...");

      var tasksToWait = new List<Task>();
      foreach (var key in _tasks.Keys) {
         if (_tasks.TryRemove(key, out var entry)) {
            await entry.Cts.CancelAsync();
            tasksToWait.Add(entry.Task);
            entry.Cts.Dispose();
         }
      }

      try {
         if (tasksToWait.Count != 0) {
            await Task.WhenAll(tasksToWait).WaitAsync(TimeSpan.FromSeconds(10));
         }
      } catch (Exception ex) {
         _logger.LogWarning(ex, "Some tasks did not stop gracefully during disposal");
      }
   }
}
