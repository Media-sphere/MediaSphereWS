namespace MediaSphereWS.Interfaces.Services;

public interface ITaskScheduler {
   /// <summary>
   /// Schedules a recurring task.
   /// </summary>
   /// <param name="source">The source identifying which component owns the task.</param>
   /// <param name="taskId">Unique identifier for the task (unique within the source).</param>
   /// <param name="interval">The time interval between executions.</param>
   /// <param name="task">The task to execute. It receives a CancellationToken that is cancelled when the task is unscheduled or the application stops.</param>
   /// <param name="executeImmediately">If the task has to be executed immediately</param>
   void ScheduleRecurring(string source, string taskId, TimeSpan interval, Func<CancellationToken, Task> task, bool executeImmediately = true);

   /// <summary>
   /// Removes a scheduled task and cancels its current execution if it's running.
   /// </summary>
   /// <param name="source">The source identifying which component owns the task.</param>
   /// <param name="taskId">Unique identifier for the task.</param>
   void Unschedule(string source, string taskId);

   /// <summary>
   /// Removes all scheduled tasks for a specific source.
   /// </summary>
   /// <param name="source">The source identifier.</param>
   void UnscheduleAll(string source);
}
