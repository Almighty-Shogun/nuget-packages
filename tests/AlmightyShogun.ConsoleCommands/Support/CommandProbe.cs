using System.Collections.Concurrent;

namespace AlmightyShogun.ConsoleCommands.Tests;

public sealed class CommandProbe
{
    public Task Started => _started.Task;

    public int Constructions => _constructions;

    public IReadOnlyList<object?[]> Calls => [.. _calls];

    private int _constructions;

    private readonly ConcurrentQueue<object?[]> _calls = new();

    private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void Constructed() => Interlocked.Increment(ref _constructions);

    public void Record(object?[] values) => _calls.Enqueue(values);

    public void SignalStarted() => _started.TrySetResult();
}
