using Microsoft.EntityFrameworkCore;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class AuthLockoutGuardTests
{
    [Fact]
    public async Task ReserveAttemptAsync_WhenLockoutIsDisabled_CountsNothing()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        for (var i = 0; i < 10; i++)
        {
            await ReserveAsync(host, user.Id);
        }

        Assert.Null(await host.GetLockoutAsync(user.Id));
    }

    [Fact]
    public async Task ReserveAttemptAsync_WhenTheLimitIsReached_LocksOnTheLastAllowedAttempt()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(3, 15));
        TestUser user = await host.AddUserAsync();

        await ReserveAsync(host, user.Id);
        await ReserveAsync(host, user.Id);

        UserLockout? beforeLimit = await host.GetLockoutAsync(user.Id);

        await ReserveAsync(host, user.Id);

        UserLockout? atLimit = await host.GetLockoutAsync(user.Id);

        Assert.Equal(2, beforeLimit?.AccessFailedCount);
        Assert.Null(beforeLimit?.LockoutEnd);
        Assert.Equal(3, atLimit?.AccessFailedCount);
        Assert.NotNull(atLimit?.LockoutEnd);
        Assert.InRange(atLimit.LockoutEnd.Value - DateTimeOffset.UtcNow, TimeSpan.FromMinutes(14), TimeSpan.FromMinutes(15));
    }

    [Fact]
    public async Task ReserveAttemptAsync_WhenTheAccountIsLocked_ThrowsWithTheLockoutEnd()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(3));
        TestUser user = await host.AddUserAsync();

        for (var i = 0; i < 3; i++)
        {
            await ReserveAsync(host, user.Id);
        }

        UserLockout? locked = await host.GetLockoutAsync(user.Id);

        AccountLockedException exception = await Assert.ThrowsAsync<AccountLockedException>(() => ReserveAsync(host, user.Id));

        Assert.Equal(locked?.LockoutEnd, exception.LockoutEnd);
        Assert.Equal(3, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
    }

    [Fact]
    public async Task ReserveAttemptAsync_WhenTheLimitIsOne_LocksOnTheFirstAttempt()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(1));
        TestUser user = await host.AddUserAsync();

        await ReserveAsync(host, user.Id);

        UserLockout? lockout = await host.GetLockoutAsync(user.Id);

        Assert.Equal(1, lockout?.AccessFailedCount);
        Assert.True(lockout?.IsLocked);
        await Assert.ThrowsAsync<AccountLockedException>(() => ReserveAsync(host, user.Id));
    }

    [Fact]
    public async Task ReserveAttemptAsync_WhenTheLockoutHasExpired_StartsANewRun()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(3));
        TestUser user = await host.AddUserAsync();

        await host.SetLockoutAsync(user.Id, 3, DateTimeOffset.UtcNow.AddMinutes(-1));

        await ReserveAsync(host, user.Id);

        UserLockout? lockout = await host.GetLockoutAsync(user.Id);

        Assert.Equal(1, lockout?.AccessFailedCount);
        Assert.Null(lockout?.LockoutEnd);
    }

    [Fact]
    public async Task ReserveAttemptAsync_WhenAttemptsRunInParallel_ReservesExactlyTheLimit()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(5));
        TestUser user = await host.AddUserAsync();

        Task<bool>[] attempts = Enumerable.Range(0, 12).Select(_ => Task.Run(async () =>
        {
            try
            {
                await ReserveAsync(host, user.Id);

                return true;
            }
            catch (AccountLockedException)
            {
                return false;
            }
        })).ToArray();

        bool[] reserved = await Task.WhenAll(attempts);

        UserLockout? lockout = await host.GetLockoutAsync(user.Id);

        Assert.Equal(5, reserved.Count(result => result));
        Assert.Equal(5, lockout?.AccessFailedCount);
        Assert.True(lockout?.IsLocked);
    }

    // CRED-1: a release or clear that lands between the failed claims and the lockout resolution leaves the count under the limit.
    [Theory]
    [InlineData(false, 3, true)]
    [InlineData(true, 1, false)]
    public async Task ReserveAttemptAsync_WhenAReleaseRacesTheLockoutResolution_ReservesWithoutLockingUnderTheLimit(
        bool clear,
        int accessFailedCount,
        bool locked
    )
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(3));
        TestUser user = await host.AddUserAsync();

        await host.SetLockoutAsync(user.Id, 3, DateTimeOffset.UtcNow.AddMinutes(15));

        host.Commands.On(IsLockoutResolution, _ => clear ? ClearAsync(host, user.Id) : ReleaseAsync(host, user.Id), 1);

        Exception? exception = await Record.ExceptionAsync(() => ReserveAsync(host, user.Id));

        UserLockout? lockout = await host.GetLockoutAsync(user.Id);

        Assert.Null(exception);
        Assert.Equal(accessFailedCount, lockout?.AccessFailedCount);
        Assert.Equal(locked, lockout?.IsLocked);
    }

    // CRED-1: a reservation that loses this race on every round gives up with a conflict instead of locking the account.
    [Fact]
    public async Task ReserveAttemptAsync_WhenEveryRoundLosesTheRace_ThrowsConcurrentSessionUpdateWithoutLockingUnderTheLimit()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(3));
        TestUser user = await host.AddUserAsync();
        int rounds = 0;

        await host.SetLockoutAsync(user.Id, 3, DateTimeOffset.UtcNow.AddMinutes(15));

        // Each round starts with the expired-lockout reset; a concurrent reservation locks the account again before the claims.
        host.Commands.On(IsExpiredLockoutReset, async _ =>
        {
            rounds++;

            await host.SetLockoutAsync(user.Id, 3, DateTimeOffset.UtcNow.AddMinutes(15));
        });
        host.Commands.On(IsLockoutResolution, _ => ReleaseAsync(host, user.Id));

        await Assert.ThrowsAsync<ConcurrentSessionUpdateException>(() => ReserveAsync(host, user.Id));

        UserLockout? lockout = await host.GetLockoutAsync(user.Id);

        Assert.Equal(3, rounds);
        Assert.Equal(2, lockout?.AccessFailedCount);
        Assert.False(lockout?.IsLocked);
    }

    [Fact]
    public async Task ReleaseAttemptAsync_WhenAttemptsAreCounted_GivesOneBack()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(5));
        TestUser user = await host.AddUserAsync();

        await host.SetLockoutAsync(user.Id, 3);

        await ReleaseAsync(host, user.Id);

        Assert.Equal(2, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
    }

    [Fact]
    public async Task ReleaseAttemptAsync_WhenTheLastAttemptLocked_UnlocksTheAccount()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(3));
        TestUser user = await host.AddUserAsync();

        await host.SetLockoutAsync(user.Id, 3, DateTimeOffset.UtcNow.AddMinutes(15));

        await ReleaseAsync(host, user.Id);

        UserLockout? lockout = await host.GetLockoutAsync(user.Id);

        Assert.Equal(2, lockout?.AccessFailedCount);
        Assert.Null(lockout?.LockoutEnd);
    }

    [Fact]
    public async Task ReleaseAttemptAsync_WhenOnlyOneAttemptIsCounted_DeletesTheRow()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(5));
        TestUser user = await host.AddUserAsync();

        await ReserveAsync(host, user.Id);
        await ReleaseAsync(host, user.Id);

        Assert.Null(await host.GetLockoutAsync(user.Id));
    }

    [Fact]
    public async Task ReleaseAttemptAsync_WhenReleasesRunInParallel_GivesBackEachAttemptOnce()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(10));
        TestUser user = await host.AddUserAsync();

        await host.SetLockoutAsync(user.Id, 6);

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => ReleaseAsync(host, user.Id))));

        Assert.Equal(2, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
    }

    [Fact]
    public async Task ReleaseAttemptAsync_WhenNothingIsCounted_LeavesNoRow()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(5));
        TestUser user = await host.AddUserAsync();

        await ReleaseAsync(host, user.Id);

        Assert.Equal(0, await host.QueryAsync(database => database.UserLockouts.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task ClearLockoutAsync_WhenTheAccountIsLocked_DeletesTheRow()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(3));
        TestUser user = await host.AddUserAsync();

        await host.SetLockoutAsync(user.Id, 3, DateTimeOffset.UtcNow.AddMinutes(15));

        await ClearAsync(host, user.Id);

        Assert.Null(await host.GetLockoutAsync(user.Id));
    }

    private static Task ReserveAsync(CredentialsHost host, int userId)
        => host.RunAsync((AuthLockoutGuard<TestUser> guard) => guard.ReserveAttemptAsync(userId, TestContext.Current.CancellationToken));

    private static Task ReleaseAsync(CredentialsHost host, int userId)
        => host.RunAsync((AuthLockoutGuard<TestUser> guard) => guard.ReleaseAttemptAsync(userId, TestContext.Current.CancellationToken));

    private static Task ClearAsync(CredentialsHost host, int userId)
        => host.RunAsync((AuthLockoutGuard<TestUser> guard) => guard.ClearLockoutAsync(userId, TestContext.Current.CancellationToken));

    private static bool IsExpiredLockoutReset(string sql)
        => sql.StartsWith("UPDATE \"user_lockouts\"") && sql.Contains("\"LockoutEnd\" <= @");

    private static bool IsLockoutResolution(string sql)
        => sql.StartsWith("UPDATE \"user_lockouts\"") && sql.Contains("SET \"LockoutEnd\" = @");
}
