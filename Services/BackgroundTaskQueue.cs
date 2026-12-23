using System.Threading.Channels;

namespace NotificationsDemo.Services;

public interface IBackgroundTaskQueue
{
    int Count { get; }
    int Capacity { get; }

    ValueTask EnqueueAsync(Func<IServiceProvider, CancellationToken, Task> task,
        CancellationToken cancellationToken = default);

    bool TryEnqueue(Func<IServiceProvider, CancellationToken, Task> task);

    IAsyncEnumerable<Func<IServiceProvider, CancellationToken, Task>> ReadAllAsync(
        CancellationToken cancellationToken);
}

public class BackgroundTaskQueue : IBackgroundTaskQueue
{
private readonly Channel<Func<IServiceProvider, CancellationToken, Task>> _channel;

public BackgroundTaskQueue(int capacity = 100)
    {
        Capacity = capacity;
        _channel = Channel.CreateBounded<Func<IServiceProvider, CancellationToken, Task>>(
            new BoundedChannelOptions(capacity)
            {
                FullMode = BoundedChannelFullMode.Wait
            });
    }

    public int Count => _channel.Reader.Count;
    public int Capacity { get; }

    public ValueTask EnqueueAsync(Func<IServiceProvider, CancellationToken, Task> task,
        CancellationToken cancellationToken = default) =>
        _channel.Writer.WriteAsync(task, cancellationToken);

    public bool TryEnqueue(Func<IServiceProvider, CancellationToken, Task> task) =>
        _channel.Writer.TryWrite(task);

    public IAsyncEnumerable<Func<IServiceProvider, CancellationToken, Task>> ReadAllAsync(
        CancellationToken cancellationToken) =>
        _channel.Reader.ReadAllAsync(cancellationToken);
}