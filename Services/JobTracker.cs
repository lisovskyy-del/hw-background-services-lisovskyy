using System.Collections.Concurrent;

namespace NotificationsDemo.Services;

public sealed class JobState(Guid id, int total)
{
    private int _succeeded;
    private int _failed;

    public Guid Id { get; } = id;
    public int Total { get; } = total;
    public int Succeeded => Volatile.Read(ref _succeeded);
    public int Failed => Volatile.Read(ref _failed);

    public string Status =>
        Succeeded + Failed < Total
            ? "Running"
            : Failed > 0
                ? "CompletedWithErrors"
                : "Completed";

    public void IncrementSucceeded() => Interlocked.Increment(ref _succeeded);
    public void IncrementFailed() => Interlocked.Increment(ref _failed);
}

public sealed class JobTracker
{
    private readonly ConcurrentDictionary<Guid, JobState> _jobs = new();

    public JobState CreateJob(int total)
    {
        var job = new JobState(Guid.NewGuid(), total);
        _jobs[job.Id] = job;
        return job;
    }

    public JobState? GetJob(Guid id) =>
        _jobs.GetValueOrDefault(id);
}