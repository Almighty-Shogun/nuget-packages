namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class AuthTwoFactorAttemptGuardTests
{
    [Fact]
    public async Task ReserveAttemptAsync_WhenTheCodesAreBlocked_RefusesWithoutCounting()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        DateTimeOffset blockedUntil = DateTimeOffset.UtcNow.AddMinutes(10);

        await host.EnrolAsync(user);
        await host.SetTwoFactorAttemptsAsync(user.Id, AuthSessionDefaults.TwoFactorFailedAttempts, blockedUntil);

        AccountLockedException exception = await Assert.ThrowsAsync<AccountLockedException>(() => ReserveAsync(host, user.Id));

        UserTwoFactor twoFactor = await host.GetTwoFactorAsync(user.Id);

        Assert.Equal(AuthSessionDefaults.TwoFactorFailedAttempts, twoFactor.FailedAttempts);
        Assert.Equal(twoFactor.BlockedUntil, exception.LockoutEnd);
    }

    [Fact]
    public async Task ReserveAttemptAsync_WhenTheLastGuessIsReserved_StartsNoBlockBeforeTheCodeIsRejected()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        await host.EnrolAsync(user);

        for (var i = 0; i < AuthSessionDefaults.TwoFactorFailedAttempts; i++)
        {
            await ReserveAsync(host, user.Id);
        }

        UserTwoFactor reserved = await host.GetTwoFactorAsync(user.Id);

        await host.RunAsync((AuthTwoFactorAttemptGuard<TestUser> guard) => guard.RejectAttemptAsync(user.Id, TestContext.Current.CancellationToken));

        Assert.Equal(AuthSessionDefaults.TwoFactorFailedAttempts, reserved.FailedAttempts);
        Assert.Null(reserved.BlockedUntil);
        Assert.NotNull((await host.GetTwoFactorAsync(user.Id)).BlockedUntil);
    }

    [Fact]
    public async Task ReserveAttemptAsync_WhenTheEnrolmentWasRemoved_ThrowsInvalidTwoFactorCode()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        await Assert.ThrowsAsync<InvalidTwoFactorCodeException>(() => ReserveAsync(host, user.Id));
    }

    [Fact]
    public async Task RejectAttemptAsync_WhenGuessesRemain_StartsNoBlock()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        await host.EnrolAsync(user);
        await host.SetTwoFactorAttemptsAsync(user.Id, AuthSessionDefaults.TwoFactorFailedAttempts - 1);

        await host.RunAsync((AuthTwoFactorAttemptGuard<TestUser> guard) => guard.RejectAttemptAsync(user.Id, TestContext.Current.CancellationToken));

        Assert.Null((await host.GetTwoFactorAsync(user.Id)).BlockedUntil);
    }

    // A guess given back means the run holds fewer wrong codes than the limit, so the block it may have started ends.
    [Fact]
    public async Task ReleaseAttemptAsync_WhenTheCodesAreBlocked_GivesTheGuessBackAndEndsTheBlock()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        await host.EnrolAsync(user);
        await host.SetTwoFactorAttemptsAsync(user.Id, AuthSessionDefaults.TwoFactorFailedAttempts, DateTimeOffset.UtcNow.AddMinutes(15));

        await host.RunAsync((AuthTwoFactorAttemptGuard<TestUser> guard) => guard.ReleaseAttemptAsync(user.Id, TestContext.Current.CancellationToken));

        UserTwoFactor twoFactor = await host.GetTwoFactorAsync(user.Id);

        Assert.Equal(AuthSessionDefaults.TwoFactorFailedAttempts - 1, twoFactor.FailedAttempts);
        Assert.Null(twoFactor.BlockedUntil);
    }

    // A release between the failed reservation and the block leaves a guess free, so the next round takes it.
    [Fact]
    public async Task ReserveAttemptAsync_WhenAReleaseRacesTheBlock_ReservesInTheNextRoundWithoutABlock()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        await host.EnrolAsync(user);

        RaceReservations(host, user.Id, 1);

        await ReserveAsync(host, user.Id);

        UserTwoFactor twoFactor = await host.GetTwoFactorAsync(user.Id);

        Assert.Equal(AuthSessionDefaults.TwoFactorFailedAttempts, twoFactor.FailedAttempts);
        Assert.Null(twoFactor.BlockedUntil);
    }

    // A reservation that loses this race on every round gives up with a conflict instead of blocking under the limit.
    [Fact]
    public async Task ReserveAttemptAsync_WhenEveryRoundLosesTheRace_ThrowsConcurrentSessionUpdateWithoutABlock()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        await host.EnrolAsync(user);

        RaceReservations(host, user.Id);

        await Assert.ThrowsAsync<ConcurrentSessionUpdateException>(() => ReserveAsync(host, user.Id));

        UserTwoFactor twoFactor = await host.GetTwoFactorAsync(user.Id);

        Assert.Equal(AuthSessionDefaults.TwoFactorFailedAttempts - 1, twoFactor.FailedAttempts);
        Assert.Null(twoFactor.BlockedUntil);
    }

    [Fact]
    public async Task ReleaseAttemptAsync_WhenNoGuessIsCounted_LeavesTheCountAtZero()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        await host.EnrolAsync(user);

        await host.RunAsync((AuthTwoFactorAttemptGuard<TestUser> guard)
            => guard.ReleaseAttemptAsync(user.Id, TestContext.Current.CancellationToken));

        Assert.Equal(0, (await host.GetTwoFactorAsync(user.Id)).FailedAttempts);
    }

    [Fact]
    public async Task ClearAttemptsAsync_WhenTheCodesAreBlocked_ResetsTheCountAndEndsTheBlock()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        await host.EnrolAsync(user);
        await host.SetTwoFactorAttemptsAsync(user.Id, AuthSessionDefaults.TwoFactorFailedAttempts, DateTimeOffset.UtcNow.AddMinutes(15));

        await host.RunAsync((AuthTwoFactorAttemptGuard<TestUser> guard)
            => guard.ClearAttemptsAsync(user.Id, TestContext.Current.CancellationToken));

        UserTwoFactor twoFactor = await host.GetTwoFactorAsync(user.Id);

        Assert.Equal(0, twoFactor.FailedAttempts);
        Assert.Null(twoFactor.BlockedUntil);
        await ReserveAsync(host, user.Id);
    }

    private static Task ReserveAsync(CredentialsHost host, int userId)
        => host.RunAsync((AuthTwoFactorAttemptGuard<TestUser> guard) => guard.ReserveAttemptAsync(userId, TestContext.Current.CancellationToken));

    // Takes the last guess just before each reservation and gives one back just before each block, as concurrent wrong and
    // failed completions would, so the reservation finds every guess taken but no block to refuse it with.
    private static void RaceReservations(CredentialsHost host, int userId, int times = int.MaxValue)
    {
        host.Commands.On(
            sql => sql.StartsWith("UPDATE \"user_two_factors\"") && sql.Contains("\"FailedAttempts\" + 1"),
            _ => host.SetTwoFactorAttemptsAsync(userId, AuthSessionDefaults.TwoFactorFailedAttempts),
            times
        );
        host.Commands.On(
            sql => sql.StartsWith("UPDATE \"user_two_factors\"") && sql.Contains("SET \"BlockedUntil\""),
            _ => host.SetTwoFactorAttemptsAsync(userId, AuthSessionDefaults.TwoFactorFailedAttempts - 1),
            times
        );
    }
}
