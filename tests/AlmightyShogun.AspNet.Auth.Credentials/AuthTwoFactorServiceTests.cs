using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class AuthTwoFactorServiceTests
{
    [Fact]
    public async Task BeginEnrolmentAsync_WhenTheUserExists_ReturnsTheSecretAndAuthenticatorUri()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync("ada", "ada@example.com");

        AuthTwoFactorResult result = await BeginAsync(host, user, "My App");

        UserTwoFactor enrolment = await host.QueryAsync(database => database.UserTwoFactors.SingleAsync(TestContext.Current.CancellationToken));

        Assert.Equal(
            $"otpauth://totp/My%20App:ada%40example.com?secret={result.Secret}&issuer=My%20App&digits=6&period={TestConfiguration.PeriodSeconds}",
            result.Uri
        );
        Assert.Equal(32, result.Secret.Length);
        Assert.False(enrolment.IsEnabled);
        Assert.NotNull(enrolment.PendingSecret);
        Assert.DoesNotContain(result.Secret, enrolment.PendingSecret);
        Assert.InRange(enrolment.PendingSecretExpiresAt!.Value - DateTimeOffset.UtcNow, TimeSpan.FromMinutes(9), TimeSpan.FromMinutes(10));
    }

    [Fact]
    public async Task BeginEnrolmentAsync_WhenAnIssuerIsConfigured_LabelsTheUriWithIt()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(new Dictionary<string, string?>
        {
            ["AuthCredentials:TwoFactor:Issuer"] = "Configured",
            ["AuthCredentials:TwoFactor:Digits"] = "8"
        });
        TestUser user = await host.AddUserAsync();

        AuthTwoFactorResult result = await BeginAsync(host, user, "Passed");

        Assert.StartsWith("otpauth://totp/Configured:", result.Uri);
        Assert.Contains("&issuer=Configured&digits=8&", result.Uri);
    }

    [Fact]
    public async Task BeginEnrolmentAsync_WhenTheUserIsUnknown_ThrowsInvalidCredentials()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => host.RunAsync((IAuthTwoFactorService<TestUser> twoFactor)
            => twoFactor.BeginEnrolmentAsync(Guid.NewGuid(), "Tests", TestContext.Current.CancellationToken)));
    }

    // A concurrent first enrolment inserts the row first, so this insert breaks the unique index and must update that row.
    [Fact]
    public async Task BeginEnrolmentAsync_WhenTheFirstInsertLosesTheRace_StoresThePendingSecretInTheWinnersRow()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        await TotpCodes.WaitForFreshStepAsync();

        host.Commands.On(IsEnrolmentInsert, command => InsertCompetingEnrolmentAsync(command, user), 1);

        AuthTwoFactorResult started = await BeginAsync(host, user, "Tests");

        UserTwoFactor stored = await host.QueryAsync(database => database.UserTwoFactors.SingleAsync(TestContext.Current.CancellationToken));

        Assert.NotEqual("competitor", stored.PendingSecret);
        Assert.NotEmpty(await CompleteAsync(host, user, TotpCodes.Code(started.Secret)));
    }

    [Fact]
    public async Task BeginEnrolmentAsync_WhenTheEnrolmentKeepsVanishing_ThrowsConcurrentSessionUpdate()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        host.Commands.On(IsEnrolmentUpdate, command => ExecuteAsync(command, "DELETE FROM \"user_two_factors\""));
        host.Commands.On(IsEnrolmentInsert, command => InsertCompetingEnrolmentAsync(command, user));

        await Assert.ThrowsAsync<ConcurrentSessionUpdateException>(() => BeginAsync(host, user, "Tests"));
    }

    [Fact]
    public async Task BeginEnrolmentAsync_WhenTheScopeTracksTheUser_LeavesTheEnrolmentOutOfIt()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthTwoFactorService<TestUser> twoFactor = scope.ServiceProvider.GetRequiredService<IAuthTwoFactorService<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        TestUser tracked = await database.Users.SingleAsync(TestContext.Current.CancellationToken);

        await twoFactor.BeginEnrolmentAsync(user.Identifier, "Tests", TestContext.Current.CancellationToken);

        Assert.Null(tracked.TwoFactor);
        Assert.Equal(1, await host.QueryAsync(other => other.UserTwoFactors.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task BeginEnrolmentAsync_WhenTheUserIsEnrolled_KeepsTheActiveSecret()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);

        await BeginAsync(host, user, "Tests");

        Assert.True(await VerifyAsync(host, user, TotpCodes.Code(enrolment.Secret)));
    }

    [Fact]
    public async Task CompleteEnrolmentAsync_WhenTheCodeIsCorrect_EnablesTwoFactorAndStoresOnlyRecoveryCodeHashes()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(new Dictionary<string, string?>
        {
            ["AuthCredentials:TwoFactor:RecoveryCodeCount"] = "4"
        });
        TestUser user = await host.AddUserAsync();

        TestEnrolment enrolment = await host.EnrolAsync(user);

        UserTwoFactor stored = await host.QueryAsync(database => database.UserTwoFactors
            .Include(twoFactor => twoFactor.RecoveryCodes)
            .SingleAsync(TestContext.Current.CancellationToken));

        Assert.Equal(4, enrolment.RecoveryCodes.Count);
        Assert.Equal(4, enrolment.RecoveryCodes.Distinct().Count());
        Assert.True(stored.IsEnabled);
        Assert.Null(stored.PendingSecret);
        Assert.DoesNotContain(enrolment.Secret, stored.Secret);
        Assert.Equal(enrolment.RecoveryCodes.Select(TokenHasher.Hash).Order(), stored.RecoveryCodes.Select(code => code.CodeHash).Order());
    }

    [Fact]
    public async Task CompleteEnrolmentAsync_WhenTheCodeIsWrong_ThrowsAndLeavesTwoFactorDisabled()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        await BeginAsync(host, user, "Tests");

        await Assert.ThrowsAsync<InvalidTwoFactorCodeException>(() => CompleteAsync(host, user, "000000"));

        Assert.False((await host.QueryAsync(database => database.UserTwoFactors.SingleAsync(TestContext.Current.CancellationToken))).IsEnabled);
    }

    [Fact]
    public async Task CompleteEnrolmentAsync_WhenNoEnrolmentWasBegun_ThrowsInvalidTwoFactorCode()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        await Assert.ThrowsAsync<InvalidTwoFactorCodeException>(() => CompleteAsync(host, user, "000000"));
    }

    [Fact]
    public async Task CompleteEnrolmentAsync_WhenThePendingSecretHasExpired_ThrowsInvalidTwoFactorCode()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        AuthTwoFactorResult started = await BeginAsync(host, user, "Tests");
        DateTimeOffset past = DateTimeOffset.UtcNow.AddMinutes(-1);

        await host.ExecuteAsync(database => database.UserTwoFactors.ExecuteUpdateAsync(
            setters => setters.SetProperty(twoFactor => twoFactor.PendingSecretExpiresAt, past),
            TestContext.Current.CancellationToken
        ));

        await Assert.ThrowsAsync<InvalidTwoFactorCodeException>(() => CompleteAsync(host, user, TotpCodes.Code(started.Secret)));
    }

    [Fact]
    public async Task CompleteEnrolmentAsync_WhenTheUserEnrolsAgain_ReplacesTheSecretAndRecoveryCodes()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        TestEnrolment first = await host.EnrolAsync(user);

        TestEnrolment second = await host.EnrolAsync(user);

        Assert.False(await VerifyAsync(host, user, first.RecoveryCodes[0]));
        Assert.True(await VerifyAsync(host, user, second.RecoveryCodes[0]));
        Assert.Equal(second.RecoveryCodes.Count, await host.QueryAsync(database => database.TwoFactorRecoveryCodes.CountAsync(TestContext.Current.CancellationToken)));
    }

    // Both completions read the pending secret before either committed; the first one's commit lands before the second's update.
    [Fact]
    public async Task CompleteEnrolmentAsync_WhenAConcurrentCompletionWithTheSameCodeWins_ThrowsInvalidTwoFactorCodeAndKeepsItsCodes()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        await TotpCodes.WaitForFreshStepAsync();

        AuthTwoFactorResult started = await BeginAsync(host, user, "Tests");
        string code = TotpCodes.Code(started.Secret, -1);
        string pendingSecret = (await host.QueryAsync(database => database.UserTwoFactors.SingleAsync(TestContext.Current.CancellationToken))).PendingSecret!;
        object expiresAt = new DateTimeOffsetToBinaryConverter().ConvertToProvider(DateTimeOffset.UtcNow.AddMinutes(5))!;

        IReadOnlyList<string> winner = await CompleteAsync(host, user, code);

        host.Commands.On(IsEnrolmentRead, command => ExecuteAsync(
            command,
            "UPDATE \"user_two_factors\" SET \"PendingSecret\" = $pending, \"PendingSecretExpiresAt\" = $expiresAt",
            ("$pending", pendingSecret),
            ("$expiresAt", expiresAt)
        ), 1);
        host.Commands.On(IsEnrolmentUpdate, command => ExecuteAsync(command, "UPDATE \"user_two_factors\" SET \"PendingSecret\" = NULL"), 1);

        await Assert.ThrowsAsync<InvalidTwoFactorCodeException>(() => CompleteAsync(host, user, code));

        List<string> stored = await host.QueryAsync(database => database.TwoFactorRecoveryCodes
            .Select(recoveryCode => recoveryCode.CodeHash)
            .ToListAsync(TestContext.Current.CancellationToken));

        Assert.Equal(winner.Select(TokenHasher.Hash).Order(), stored.Order());
    }

    [Fact]
    public async Task CompleteEnrolmentAsync_WhenTheGuardedUpdateIsADeadlockVictim_RetriesAndEnablesTwoFactor()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        await TotpCodes.WaitForFreshStepAsync();

        AuthTwoFactorResult started = await BeginAsync(host, user, "Tests");

        host.Commands.Throw(IsEnrolmentUpdate, TestDbException.Deadlock, 1);

        IReadOnlyList<string> recoveryCodes = await CompleteAsync(host, user, TotpCodes.Code(started.Secret, -1));

        UserTwoFactor stored = await host.QueryAsync(database => database.UserTwoFactors
            .Include(twoFactor => twoFactor.RecoveryCodes)
            .SingleAsync(TestContext.Current.CancellationToken));

        Assert.True(stored.IsEnabled);
        Assert.Null(stored.PendingSecret);
        Assert.Equal(recoveryCodes.Select(TokenHasher.Hash).Order(), stored.RecoveryCodes.Select(code => code.CodeHash).Order());
    }

    [Fact]
    public async Task CompleteEnrolmentAsync_WhenCodesHaveEightDigits_AcceptsThem()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(new Dictionary<string, string?>
        {
            ["AuthCredentials:TwoFactor:Digits"] = "8"
        });
        TestUser user = await host.AddUserAsync();

        await TotpCodes.WaitForFreshStepAsync();

        AuthTwoFactorResult started = await BeginAsync(host, user, "Tests");

        await CompleteAsync(host, user, TotpCodes.Code(started.Secret, 0, 8));

        Assert.True(await VerifyAsync(host, user, TotpCodes.Code(started.Secret, 1, 8)));
    }

    [Fact]
    public async Task VerifyAsync_WhenTheCodeIsCurrent_AcceptsItOnce()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);
        string code = TotpCodes.Code(enrolment.Secret);

        Assert.True(await VerifyAsync(host, user, code));
        Assert.False(await VerifyAsync(host, user, code));
    }

    [Fact]
    public async Task VerifyAsync_WhenTheCodeIsFromAnEarlierStepThanTheLastAccepted_RefusesIt()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);

        Assert.True(await VerifyAsync(host, user, TotpCodes.Code(enrolment.Secret, 1)));
        Assert.False(await VerifyAsync(host, user, TotpCodes.Code(enrolment.Secret)));
    }

    [Fact]
    public async Task VerifyAsync_WhenARecoveryCodeIsUsed_AcceptsItOnce()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);

        Assert.True(await VerifyAsync(host, user, enrolment.RecoveryCodes[0]));
        Assert.False(await VerifyAsync(host, user, enrolment.RecoveryCodes[0]));
        Assert.NotNull((await host.QueryAsync(database => database.TwoFactorRecoveryCodes
            .SingleAsync(code => code.CodeHash == TokenHasher.Hash(enrolment.RecoveryCodes[0]), TestContext.Current.CancellationToken))).UsedAt);
    }

    [Fact]
    public async Task VerifyAsync_WhenTheCodeIsWrong_ReturnsFalseAndCountsTheAttempt()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(5));
        TestUser user = await host.AddUserAsync();

        await host.EnrolAsync(user);

        Assert.False(await VerifyAsync(host, user, "wrong"));
        Assert.Equal(1, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
        Assert.Equal(1, (await host.GetTwoFactorAsync(user.Id)).FailedAttempts);
    }

    [Fact]
    public async Task VerifyAsync_WhenTheCodeIsAccepted_ClearsTheFailures()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(5));
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);

        await host.SetLockoutAsync(user.Id, 3);

        Assert.True(await VerifyAsync(host, user, enrolment.RecoveryCodes[0]));
        Assert.Null(await host.GetLockoutAsync(user.Id));
    }

    [Fact]
    public async Task VerifyAsync_WhenTheAccountIsLocked_ThrowsAccountLocked()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(3));
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);

        await host.SetLockoutAsync(user.Id, 3, DateTimeOffset.UtcNow.AddMinutes(15));

        await Assert.ThrowsAsync<AccountLockedException>(() => VerifyAsync(host, user, enrolment.RecoveryCodes[0]));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task VerifyAsync_WhenWrongCodesOfVerificationsAndSignInsReachFive_RefusesEvenACorrectCodeOfEither(bool lockoutEnabled)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(lockoutEnabled ? TestConfiguration.Lockout(10) : null);
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);
        AuthLoginResult<TestUser> login = await host.LoginAsync();

        for (var i = 0; i < AuthSessionDefaults.TwoFactorFailedAttempts - 2; i++)
        {
            Assert.False(await VerifyAsync(host, user, "not-a-recovery-code"));
        }

        await Assert.ThrowsAsync<InvalidTwoFactorCodeException>(() => host.CompleteTwoFactorLoginAsync(login.Challenge!, "not-a-recovery-code"));

        Assert.Null((await host.GetTwoFactorAsync(user.Id)).BlockedUntil);
        Assert.False(await VerifyAsync(host, user, TotpCodes.Code(enrolment.Secret, 10)));

        UserTwoFactor blocked = await host.GetTwoFactorAsync(user.Id);

        Assert.NotNull(blocked.BlockedUntil);

        AccountLockedException exception = await Assert.ThrowsAsync<AccountLockedException>(()
            => VerifyAsync(host, user, enrolment.RecoveryCodes[0]));

        Assert.Equal(blocked.BlockedUntil, exception.LockoutEnd);
        await Assert.ThrowsAsync<AccountLockedException>(() => host.CompleteTwoFactorLoginAsync(login.Challenge!, TotpCodes.Code(enrolment.Secret)));
        Assert.Equal(lockoutEnabled ? 5 : null, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);

        // Ages the block, as fifteen minutes passing would; the refused recovery code was not spent.
        await host.SetTwoFactorAttemptsAsync(user.Id, AuthSessionDefaults.TwoFactorFailedAttempts, DateTimeOffset.UtcNow.AddSeconds(-1));

        Assert.True(await VerifyAsync(host, user, enrolment.RecoveryCodes[0]));
    }

    [Fact]
    public async Task VerifyAsync_WhenACorrectCodeFollowsFourWrongOnes_AcceptsItAndResetsTheCount()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);

        for (var i = 0; i < AuthSessionDefaults.TwoFactorFailedAttempts - 1; i++)
        {
            Assert.False(await VerifyAsync(host, user, "not-a-recovery-code"));
        }

        Assert.True(await VerifyAsync(host, user, enrolment.RecoveryCodes[0]));
        Assert.Equal(0, (await host.GetTwoFactorAsync(user.Id)).FailedAttempts);
    }

    [Fact]
    public async Task VerifyAsync_WhenTheUserHasNoEnrolment_ThrowsInvalidTwoFactorCode()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        await Assert.ThrowsAsync<InvalidTwoFactorCodeException>(() => VerifyAsync(host, user, "000000"));
    }

    [Fact]
    public async Task VerifyAsync_WhenTheEnrolmentIsOnlyPending_ReturnsFalse()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        AuthTwoFactorResult started = await BeginAsync(host, user, "Tests");

        Assert.False(await VerifyAsync(host, user, TotpCodes.Code(started.Secret)));
    }

    [Fact]
    public async Task VerifyAsync_WhenTheUserIsUnknown_ThrowsInvalidCredentials()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => host.RunAsync((IAuthTwoFactorService<TestUser> twoFactor)
            => twoFactor.VerifyAsync(Guid.NewGuid(), "000000", TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task VerifyAsync_WhenOneClaimIsADeadlockVictim_RetriesAndAccepts()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);

        host.Commands.Throw(IsRecoveryCodeClaim, TestDbException.Deadlock, 1);

        Assert.True(await VerifyAsync(host, user, enrolment.RecoveryCodes[0]));
    }

    [Fact]
    public async Task VerifyAsync_WhenEveryClaimIsADeadlockVictim_ThrowsConcurrentSessionUpdateAndGivesTheAttemptBack()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(5));
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);

        await host.SetLockoutAsync(user.Id, 2);

        host.Commands.Throw(IsRecoveryCodeClaim, TestDbException.Deadlock);

        ConcurrentSessionUpdateException exception = await Assert.ThrowsAsync<ConcurrentSessionUpdateException>(()
            => VerifyAsync(host, user, enrolment.RecoveryCodes[0]));

        Assert.IsType<TestDbException>(exception.InnerException);
        Assert.Equal(2, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
        Assert.Equal(0, (await host.GetTwoFactorAsync(user.Id)).FailedAttempts);

        host.Commands.Clear();

        Assert.True(await VerifyAsync(host, user, enrolment.RecoveryCodes[0]));
    }

    [Fact]
    public async Task VerifyAsync_WhenAConcurrentRequestClaimsTheCodeFirst_ReturnsFalse()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);

        host.Commands.Throw(IsRecoveryCodeClaim, TestDbException.Conflict, 1);

        Assert.False(await VerifyAsync(host, user, enrolment.RecoveryCodes[0]));
    }

    [Fact]
    public async Task VerifyAsync_WhenTheClaimFailsWithoutAConflict_GivesTheAttemptBack()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(5));
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);

        await host.SetLockoutAsync(user.Id, 2);

        host.Commands.Throw(IsRecoveryCodeClaim, TestDbException.Failure, 1);

        await Assert.ThrowsAsync<TestDbException>(() => VerifyAsync(host, user, enrolment.RecoveryCodes[0]));

        Assert.Equal(2, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
        Assert.Equal(0, (await host.GetTwoFactorAsync(user.Id)).FailedAttempts);
    }

    // CRED-2: the code is spent once accepted, so a failing clear of the failure count must not turn it into an error.
    [Fact]
    public async Task VerifyAsync_WhenClearingTheFailuresFailsAfterTheCodeIsAccepted_ReturnsTrue()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(5));
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);

        host.Commands.Throw(
            sql => sql.StartsWith("DELETE FROM \"user_lockouts\"") && !sql.Contains("\"AccessFailedCount\""),
            TestDbException.Failure
        );

        Assert.True(await VerifyAsync(host, user, enrolment.RecoveryCodes[0]));
        Assert.Equal(1, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
        Assert.False(await VerifyAsync(host, user, enrolment.RecoveryCodes[0]));
    }

    [Fact]
    public async Task DisableAsync_WhenTheUserIsEnrolled_DeletesTheEnrolmentAndRecoveryCodes()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        await host.EnrolAsync(user);
        await DisableAsync(host, user.Identifier);

        AuthLoginResult<TestUser> login = await host.LoginAsync();

        Assert.False(login.RequiresTwoFactor);
        Assert.Equal(0, await host.QueryAsync(database => database.UserTwoFactors.CountAsync(TestContext.Current.CancellationToken)));
        Assert.Equal(0, await host.QueryAsync(database => database.TwoFactorRecoveryCodes.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task DisableAsync_WhenTheUserIsNotEnrolled_DoesNothing()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        await DisableAsync(host, user.Identifier);

        Assert.Equal(0, await host.QueryAsync(database => database.UserTwoFactors.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task DisableAsync_WhenCalledTwice_DeletesTheRowsWithoutAnError()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        await host.EnrolAsync(user);
        await DisableAsync(host, user.Identifier);
        await DisableAsync(host, user.Identifier);

        Assert.Equal(0, await host.QueryAsync(database => database.UserTwoFactors.CountAsync(TestContext.Current.CancellationToken)));
        Assert.Equal(0, await host.QueryAsync(database => database.TwoFactorRecoveryCodes.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task DisableAsync_WhenAConcurrentDisableRemovedTheRowsFirst_Succeeds()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        await host.EnrolAsync(user);

        host.Commands.On(sql => sql.StartsWith("DELETE FROM \"two_factor_recovery_codes\""), command => ExecuteAsync(
            command,
            "DELETE FROM \"two_factor_recovery_codes\"; DELETE FROM \"user_two_factors\""
        ), 1);

        await DisableAsync(host, user.Identifier);

        Assert.Equal(0, await host.QueryAsync(database => database.UserTwoFactors.CountAsync(TestContext.Current.CancellationToken)));
        Assert.Equal(0, await host.QueryAsync(database => database.TwoFactorRecoveryCodes.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task DisableAsync_WhenTheUserIsUnknown_ThrowsInvalidCredentials()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => DisableAsync(host, Guid.NewGuid()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task BeginEnrolmentAsync_WhenTheCallerHoldsATransaction_ThrowsBeforeAnyStatement(bool ambient)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        await host.AssertRefusedInTransactionAsync(ambient, nameof(IAuthTwoFactorService<TestUser>.BeginEnrolmentAsync), (IAuthTwoFactorService<TestUser> twoFactor)
            => twoFactor.BeginEnrolmentAsync(user.Identifier, "Tests", TestContext.Current.CancellationToken));

        Assert.Equal(0, await host.QueryAsync(database => database.UserTwoFactors.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompleteEnrolmentAsync_WhenTheCallerHoldsATransaction_ThrowsBeforeAnyStatement(bool ambient)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        await TotpCodes.WaitForFreshStepAsync();
        AuthTwoFactorResult started = await BeginAsync(host, user, "Tests");
        string code = TotpCodes.Code(started.Secret);

        await host.AssertRefusedInTransactionAsync(ambient, nameof(IAuthTwoFactorService<TestUser>.CompleteEnrolmentAsync), (IAuthTwoFactorService<TestUser> twoFactor)
            => twoFactor.CompleteEnrolmentAsync(user.Identifier, code, TestContext.Current.CancellationToken));

        Assert.False((await host.QueryAsync(database => database.UserTwoFactors.SingleAsync(TestContext.Current.CancellationToken))).IsEnabled);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task VerifyAsync_WhenTheCallerHoldsATransaction_ThrowsBeforeAnyStatement(bool ambient)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(3));
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);
        string code = TotpCodes.Code(enrolment.Secret);

        await host.AssertRefusedInTransactionAsync(ambient, nameof(IAuthTwoFactorService<TestUser>.VerifyAsync), (IAuthTwoFactorService<TestUser> twoFactor)
            => twoFactor.VerifyAsync(user.Identifier, code, TestContext.Current.CancellationToken));

        Assert.True(await VerifyAsync(host, user, code));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DisableAsync_WhenTheCallerHoldsATransaction_ThrowsBeforeAnyStatement(bool ambient)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        await host.EnrolAsync(user);

        await host.AssertRefusedInTransactionAsync(ambient, nameof(IAuthTwoFactorService<TestUser>.DisableAsync), (IAuthTwoFactorService<TestUser> twoFactor)
            => twoFactor.DisableAsync(user.Identifier, TestContext.Current.CancellationToken));

        Assert.Equal(1, await host.QueryAsync(database => database.UserTwoFactors.CountAsync(TestContext.Current.CancellationToken)));
    }

    // The guess is reserved before the lockout, so a locked account gives it back, or each refused code would use one up.
    [Fact]
    public async Task VerifyAsync_WhenTheAccountIsLocked_GivesTheGuessBackAndKeepsTheLockout()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(3));
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);

        await host.SetLockoutAsync(user.Id, 3, DateTimeOffset.UtcNow.AddMinutes(15));

        await Assert.ThrowsAsync<AccountLockedException>(() => VerifyAsync(host, user, enrolment.RecoveryCodes[0]));

        Assert.Equal(0, (await host.GetTwoFactorAsync(user.Id)).FailedAttempts);
        Assert.Equal(3, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
    }

    private static bool IsEnrolmentInsert(string sql) => sql.StartsWith("INSERT INTO \"user_two_factors\"");

    private static bool IsEnrolmentUpdate(string sql) => sql.StartsWith("UPDATE \"user_two_factors\"");

    private static bool IsEnrolmentRead(string sql) => sql.StartsWith("SELECT") && sql.Contains("FROM \"user_two_factors\"");

    // A concurrent writer's statement, on the intercepted command's connection so SQLite's single writer cannot block it.
    private static async Task ExecuteAsync(DbCommand command, string sql, params (string Name, object Value)[] parameters)
    {
        await using DbCommand concurrent = command.Connection!.CreateCommand();

        concurrent.Transaction = command.Transaction;
        concurrent.CommandText = sql;

        foreach ((string name, object value) in parameters)
        {
            DbParameter parameter = concurrent.CreateParameter();

            parameter.ParameterName = name;
            parameter.Value = value;
            concurrent.Parameters.Add(parameter);
        }

        await concurrent.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private static Task InsertCompetingEnrolmentAsync(DbCommand command, TestUser user) => ExecuteAsync(
        command,
        "INSERT INTO \"user_two_factors\" (\"UserId\", \"IsEnabled\", \"Secret\", \"PendingSecret\", \"CreatedAt\", \"FailedAttempts\") VALUES ($userId, 0, '', 'competitor', 0, 0)",
        ("$userId", user.Id)
    );

    private static bool IsRecoveryCodeClaim(string sql) => sql.StartsWith("UPDATE \"two_factor_recovery_codes\"");

    private static Task<AuthTwoFactorResult> BeginAsync(CredentialsHost host, TestUser user, string issuer)
        => host.RunAsync((IAuthTwoFactorService<TestUser> twoFactor)
            => twoFactor.BeginEnrolmentAsync(user.Identifier, issuer, TestContext.Current.CancellationToken));

    private static Task<IReadOnlyList<string>> CompleteAsync(CredentialsHost host, TestUser user, string code)
        => host.RunAsync((IAuthTwoFactorService<TestUser> twoFactor)
            => twoFactor.CompleteEnrolmentAsync(user.Identifier, code, TestContext.Current.CancellationToken));

    private static Task<bool> VerifyAsync(CredentialsHost host, TestUser user, string code)
        => host.RunAsync((IAuthTwoFactorService<TestUser> twoFactor)
            => twoFactor.VerifyAsync(user.Identifier, code, TestContext.Current.CancellationToken));

    private static Task DisableAsync(CredentialsHost host, Guid identifier)
        => host.RunAsync((IAuthTwoFactorService<TestUser> twoFactor) => twoFactor.DisableAsync(identifier, TestContext.Current.CancellationToken));
}
