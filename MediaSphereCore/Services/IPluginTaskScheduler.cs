namespace MediaSphereCore.Services;

public interface IPluginTaskScheduler {
    /// <summary>
    /// Schedules a recurring task.
    /// </summary>
    /// <param name="taskId">Unique identifier for the task.</param>
    /// <param name="interval">The time interval between executions.</param>
    /// <param name="task">The task to execute. It receives a CancellationToken that is cancelled when the task is unscheduled or the application stops.</param>
    /// <param name="executeImmediately">If the task has to be executed immediately</param>
    void ScheduleRecurring(string taskId, TimeSpan interval, Func<CancellationToken, Task> task, bool executeImmediately = true);

    /// <summary>
    /// Removes a scheduled task and cancels its current execution if it's running.
    /// </summary>
    /// <param name="taskId">Unique identifier for the task.</param>
    void Unschedule(string taskId);
}
