namespace AlmightyShogun.AspNet.MaintenanceMode.Tests;

public sealed class MaintenanceSnapshotTests
{
    private static readonly DateTimeOffset _now = new(2027, 1, 1, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(true, true, -60, true)]
    [InlineData(true, true, 0, true)]
    [InlineData(true, true, 60, false)]
    [InlineData(true, false, -60, false)]
    [InlineData(false, true, -60, false)]
    public void IsExpiredAt_WhenGivenAState_ReturnsWhetherTheWindowHasExpired(
        bool enabled,
        bool autoDisable,
        int endsInSeconds,
        bool expected
    )
    {
        MaintenanceSnapshot snapshot = Snapshot(enabled, autoDisable, null, _now.AddSeconds(endsInSeconds));

        Assert.Equal(expected, snapshot.IsExpiredAt(_now));
    }

    [Fact]
    public void IsExpiredAt_WhenThereIsNoEnd_ReturnsFalse()
    {
        Assert.False(Snapshot(true, true, null, null).IsExpiredAt(_now));
    }

    [Theory]
    [InlineData(true, null, true)]
    [InlineData(true, -60, true)]
    [InlineData(true, 0, true)]
    [InlineData(true, 60, false)]
    [InlineData(false, null, false)]
    public void IsActiveAt_WhenGivenAState_ReturnsWhetherTheWindowHasStarted(bool enabled, int? startsInSeconds, bool expected)
    {
        DateTimeOffset? startsAt = startsInSeconds is { } seconds ? _now.AddSeconds(seconds) : null;

        Assert.Equal(expected, Snapshot(enabled, false, startsAt, null).IsActiveAt(_now));
    }

    [Fact]
    public void ToState_WhenCalled_CopiesThePublicValues()
    {
        MaintenanceSnapshot snapshot = Snapshot(true, false, _now, _now.AddHours(1)) with
        {
            Message = "Down",
            EnabledAt = _now.AddMinutes(-1)
        };

        MaintenanceState state = snapshot.ToState();

        Assert.Equal(
            new MaintenanceState
            {
                IsEnabled = true,
                Message = "Down",
                StartsAt = _now,
                EndsAt = _now.AddHours(1),
                EnabledAt = _now.AddMinutes(-1)
            },
            state
        );
    }

    private static MaintenanceSnapshot Snapshot(bool enabled, bool autoDisable, DateTimeOffset? startsAt, DateTimeOffset? endsAt) => new()
    {
        Source = new PersistedMaintenanceState(),
        IsEnabled = enabled,
        AutoDisableWhenExpired = autoDisable,
        StartsAt = startsAt,
        EndsAt = endsAt,
        AllowedPaths = [],
        AllowedPathPrefixes = [],
        AllowedIpAddresses = MaintenanceAddressSet.Empty
    };
}
