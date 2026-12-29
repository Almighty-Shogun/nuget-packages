namespace AlmightyShogun.AspNet.Localization.Tests;

// Moves the wall clock back without moving the monotonic clock. FakeTimeProvider cannot: it refuses an earlier UTC time and derives its timestamp from it.
public sealed class ManualTimeProvider : TimeProvider
{
    public TimeSpan Elapsed { get; set; }

    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public DateTimeOffset UtcNow { get; set; } = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public override DateTimeOffset GetUtcNow() => UtcNow;

    public override long GetTimestamp() => Elapsed.Ticks;
}
