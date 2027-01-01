using Microsoft.Extensions.Time.Testing;

namespace AlmightyShogun.AspNet.MaintenanceMode.Tests;

public sealed class SignalingTimeProvider(DateTimeOffset start) : FakeTimeProvider(start)
{
    public TimeSpan LastDueTime { get; private set; }

    // Completes when the next timer is created: take it before the code under test can create that timer.
    public Task TimerCreated => Volatile.Read(ref _timerCreated).Task;

    private TaskCompletionSource _timerCreated = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        ITimer timer = base.CreateTimer(callback, state, dueTime, period);

        LastDueTime = dueTime;

        TaskCompletionSource next = new(TaskCreationOptions.RunContinuationsAsynchronously);

        Interlocked.Exchange(ref _timerCreated, next).TrySetResult();

        return timer;
    }
}
