namespace AlmightyShogun.AspNet.MaintenanceMode.Tests;

internal sealed class FakeMaintenanceStore : IMaintenanceStore
{
    public int ClearCount { get; private set; }

    public PersistedMaintenanceState? Written { get; private set; }

    public DiskRead Read { get; set; } = new(DiskReadOutcome.Missing, null);

    public static FakeMaintenanceStore Loaded(PersistedMaintenanceState state)
        => new() { Read = new DiskRead(DiskReadOutcome.Loaded, state) };

    public ValueTask<DiskRead> ReadAsync() => ValueTask.FromResult(Read);

    public Task WriteAsync(PersistedMaintenanceState state)
    {
        Written = state;
        Read = new DiskRead(DiskReadOutcome.Loaded, state);

        return Task.CompletedTask;
    }

    public Task ClearAsync()
    {
        ClearCount++;
        Read = new DiskRead(DiskReadOutcome.Missing, null);

        return Task.CompletedTask;
    }
}
