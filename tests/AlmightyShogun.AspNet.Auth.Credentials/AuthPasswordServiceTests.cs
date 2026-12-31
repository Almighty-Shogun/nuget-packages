using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore.Storage;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class AuthPasswordServiceTests
{
    private const string _newPassword = "Battery-Staple-42";

    [Fact]
    public async Task ChangePasswordAsync_WhenTheCurrentPasswordIsCorrect_ReplacesItAndRevokesTheOtherSessions()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        AuthSessionResult<TestUser> current = (await host.LoginAsync()).Session!;
        AuthSessionResult<TestUser> other = (await host.LoginAsync()).Session!;
        string? resetToken = await RequestResetAsync(host, user.Email);

        await ChangeAsync(host, user, ChangeRequest(), current.RefreshToken);

        Assert.False(await IsRevokedAsync(host, current.RefreshToken));
        Assert.True(await IsRevokedAsync(host, other.RefreshToken));
        await Assert.ThrowsAsync<InvalidCredentialsException>(() => host.LoginAsync());
        await host.LoginAsync(password: _newPassword);
        await Assert.ThrowsAsync<InvalidPasswordResetTokenException>(() => CompleteResetAsync(host, ResetRequest(resetToken!, "Another-Password-7")));
    }

    [Fact]
    public async Task ChangePasswordAsync_WhenNoSessionIsKept_RevokesEverySessionAndRetiresChallenges()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        AuthSessionResult<TestUser> session = (await host.LoginAsync()).Session!;
        TestEnrolment enrolment = await host.EnrolAsync(user);
        AuthLoginResult<TestUser> login = await host.LoginAsync();

        await ChangeAsync(host, user, ChangeRequest());

        Assert.True(await IsRevokedAsync(host, session.RefreshToken));
        await Assert.ThrowsAsync<InvalidTwoFactorChallengeException>(() => host.CompleteTwoFactorLoginAsync(login.Challenge!, enrolment.RecoveryCodes[0]));
    }

    // Fix 3: an email-change link issued under the old password must not outlive the change.
    [Fact]
    public async Task ChangePasswordAsync_WhenAnEmailChangeIsPending_RetiresItsToken()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        string changeToken = await RequestEmailChangeAsync(host, user);

        await ChangeAsync(host, user, ChangeRequest());

        await Assert.ThrowsAsync<InvalidEmailVerificationTokenException>(() => CompleteEmailChangeAsync(host, changeToken));
    }

    [Fact]
    public async Task ChangePasswordAsync_WhenTheCurrentPasswordIsWrong_ThrowsInvalidCredentialsAndCountsTowardLockout()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(3));
        TestUser user = await host.AddUserAsync();

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => ChangeAsync(host, user, ChangeRequest("Wrong-Password-1")));

        Assert.Equal(1, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
        await host.LoginAsync();
    }

    [Fact]
    public async Task ChangePasswordAsync_WhenTheConfirmationDiffers_ThrowsPasswordMismatch()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        await Assert.ThrowsAsync<PasswordMismatchException>(()
            => ChangeAsync(host, user, ChangeRequest(confirmPassword: "Something-Else-1")));
    }

    [Fact]
    public async Task ChangePasswordAsync_WhenTheNewPasswordIsTheCurrentOne_ThrowsPasswordReused()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        await Assert.ThrowsAsync<PasswordReusedException>(()
            => ChangeAsync(host, user, ChangeRequest(newPassword: CredentialsHost.Password, confirmPassword: CredentialsHost.Password)));
    }

    [Fact]
    public async Task ChangePasswordAsync_WhenTheUserIsUnknown_ThrowsInvalidCredentials()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser stranger = new() { Username = "nobody", Email = "nobody@example.com" };

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => ChangeAsync(host, stranger, ChangeRequest()));
    }

    [Fact]
    public async Task ChangePasswordAsync_WhenAConcurrentWriteRewritesTheHashOnce_RetriesAndChangesThePassword()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        RewriteHashBeforeTheGuardedUpdate(host, 1);

        await ChangeAsync(host, user, ChangeRequest());

        await host.LoginAsync(password: _newPassword);
    }

    [Fact]
    public async Task ChangePasswordAsync_WhenEveryGuardedUpdateLoses_ThrowsConcurrentSessionUpdateAndChangesNothing()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        AuthSessionResult<TestUser> session = (await host.LoginAsync()).Session!;

        RewriteHashBeforeTheGuardedUpdate(host);

        ConcurrentSessionUpdateException exception = await Assert.ThrowsAsync<ConcurrentSessionUpdateException>(()
            => ChangeAsync(host, user, ChangeRequest()));

        Assert.Null(exception.InnerException);
        Assert.False(await IsRevokedAsync(host, session.RefreshToken));

        // Sign-in runs a guarded password update of its own, which the hook would also catch.
        host.Commands.Clear();

        await host.LoginAsync();
    }

    [Fact]
    public async Task ChangePasswordAsync_WhenEveryCommitLosesToAConflict_ThrowsConcurrentSessionUpdate()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        FailEachCommitAfterThePasswordUpdate(host);

        ConcurrentSessionUpdateException exception = await Assert.ThrowsAsync<ConcurrentSessionUpdateException>(()
            => ChangeAsync(host, user, ChangeRequest()));

        Assert.IsType<TestDbException>(exception.InnerException);

        // Sign-in runs a guarded password update of its own, which the hook would also catch.
        host.Commands.Clear();

        await host.LoginAsync();
    }

    [Fact]
    public async Task RequestForgotPasswordAsync_WhenNoAccountMatches_ReturnsNullAfterTheMinimumDuration()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(new Dictionary<string, string?>
        {
            ["AuthCredentials:ForgotPasswordMinimumMilliseconds"] = "300"
        });

        long startedAt = Stopwatch.GetTimestamp();

        string? token = await RequestResetAsync(host, "nobody@example.com");

        Assert.Null(token);
        Assert.True(Stopwatch.GetElapsedTime(startedAt) >= TimeSpan.FromMilliseconds(285), "The unknown address answered before the minimum duration.");
    }

    [Fact]
    public async Task RequestForgotPasswordAsync_WhenTheAccountExists_StoresOneHashedTokenThatReplacesThePreviousOne()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(new Dictionary<string, string?>
        {
            ["AuthCredentials:ForgotPasswordMinimumMilliseconds"] = "300"
        });
        TestUser user = await host.AddUserAsync();
        long startedAt = Stopwatch.GetTimestamp();

        string? first = await RequestResetAsync(host, user.Email);

        Assert.True(Stopwatch.GetElapsedTime(startedAt) >= TimeSpan.FromMilliseconds(285), "The known address answered before the minimum duration.");

        string? second = await RequestResetAsync(host, user.Email);

        PasswordResetToken stored = await host.QueryAsync(database => database.PasswordResetTokens.SingleAsync(TestContext.Current.CancellationToken));

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.Equal(TokenHasher.Hash(second), stored.TokenHash);
        Assert.Equal(CredentialsHost.IpAddress, stored.RequestedIpAddress);
        Assert.Equal(stored.CreatedAt.AddMinutes(60), stored.ExpiresAt, TimeSpan.FromMilliseconds(1));
        await Assert.ThrowsAsync<InvalidPasswordResetTokenException>(() => CompleteResetAsync(host, ResetRequest(first)));
    }

    // Fix 4: a failed write answers as an unknown address would, so the response does not reveal the account.
    [Fact]
    public async Task RequestForgotPasswordAsync_WhenEveryTokenWriteConflicts_ReturnsNullAfterTheMinimumDurationAndLogsAnError()
    {
        RecordingLogger<AuthPasswordService<TestUser>> logger = new();

        await using CredentialsHost host = await CredentialsHost.StartAsync(
            new Dictionary<string, string?> { ["AuthCredentials:ForgotPasswordMinimumMilliseconds"] = "300" },
            configureServices: services => services.AddSingleton<ILogger<AuthPasswordService<TestUser>>>(logger)
        );
        TestUser user = await host.AddUserAsync();

        host.Commands.Throw(IsResetTokenInsert, TestDbException.Conflict);

        long startedAt = Stopwatch.GetTimestamp();

        string? token = await RequestResetAsync(host, user.Email);

        Assert.Null(token);
        Assert.True(Stopwatch.GetElapsedTime(startedAt) >= TimeSpan.FromMilliseconds(285), "The failed write answered before the minimum duration.");
        Assert.Contains(logger.Entries, entry => entry.Level is LogLevel.Error);
        Assert.Equal(0, await host.QueryAsync(database => database.PasswordResetTokens.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task RequestForgotPasswordAsync_WhenOneTokenWriteConflicts_RetriesAndReturnsAWorkingToken()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        host.Commands.Throw(IsResetTokenInsert, TestDbException.Conflict, 1);

        string? token = await RequestResetAsync(host, user.Email);

        Assert.NotNull(token);
        await CompleteResetAsync(host, ResetRequest(token));
        await host.LoginAsync(password: _newPassword);
    }

    [Fact]
    public async Task RequestForgotPasswordAsync_WhenTheTokenCommitFailsWithADatabaseError_LogsItAndReturnsNull()
    {
        RecordingLogger<AuthPasswordService<TestUser>> logger = new();

        await using CredentialsHost host = await CredentialsHost.StartAsync(
            configureServices: services => services.AddSingleton<ILogger<AuthPasswordService<TestUser>>>(logger)
        );
        TestUser user = await host.AddUserAsync();

        host.Commits.FailNext(TestDbException.Failure);

        string? token = await RequestResetAsync(host, user.Email);

        Assert.Null(token);
        Assert.Equal(1, host.Commits.Failed);
        Assert.Contains(logger.Entries, entry => entry is { Level: LogLevel.Error, Exception: TestDbException });
        Assert.Equal(0, await host.QueryAsync(database => database.PasswordResetTokens.CountAsync(TestContext.Current.CancellationToken)));
    }

    // One scope keeps the token it wrote, so the second request must not rely on that copy after the reset spent it.
    [Fact]
    public async Task CompleteForgotPasswordAsync_WhenOneScopeRequestsAndResetsTwice_AcceptsTheSecondToken()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthPasswordService passwords = scope.ServiceProvider.GetRequiredService<IAuthPasswordService>();
        ForgotPasswordRequest request = new() { Email = user.Email };
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        string? first = await passwords.RequestForgotPasswordAsync(request, CredentialsHost.IpAddress, cancellationToken);

        await passwords.CompleteForgotPasswordAsync(ResetRequest(first!), cancellationToken);

        string? second = await passwords.RequestForgotPasswordAsync(request, CredentialsHost.IpAddress, cancellationToken);

        await passwords.CompleteForgotPasswordAsync(ResetRequest(second!, "Another-Password-7"), cancellationToken);

        await host.LoginAsync(password: "Another-Password-7");
    }

    [Fact]
    public async Task RequestForgotPasswordAsync_WhenTheAccountExists_LeavesNothingTracked()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthPasswordService passwords = scope.ServiceProvider.GetRequiredService<IAuthPasswordService>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();

        string? token = await passwords.RequestForgotPasswordAsync(
            new ForgotPasswordRequest { Email = user.Email },
            CredentialsHost.IpAddress,
            TestContext.Current.CancellationToken
        );

        Assert.NotNull(token);
        Assert.Empty(database.ChangeTracker.Entries());
    }

    // A newer request rewrites the one token row of the user between the read of token A and its redemption.
    [Fact]
    public async Task CompleteForgotPasswordAsync_WhenANewerRequestReplacedTheTokenAfterItWasRead_ThrowsAndKeepsThePassword()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        string? superseded = await RequestResetAsync(host, user.Email);
        string? newer = null;

        host.Commands.On(sql => sql.StartsWith("SELECT") && sql.Contains("FROM \"users\""), async _ => newer = await RequestResetAsync(host, user.Email), 1);

        await Assert.ThrowsAsync<InvalidPasswordResetTokenException>(() => CompleteResetAsync(host, ResetRequest(superseded!)));

        Assert.NotNull(newer);
        await host.LoginAsync();
        await CompleteResetAsync(host, ResetRequest(newer));
        await host.LoginAsync(password: _newPassword);
    }

    [Fact]
    public async Task CompleteForgotPasswordAsync_WhenAnEmailChangeIsPending_RetiresItsToken()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        string changeToken = await RequestEmailChangeAsync(host, user);
        string? resetToken = await RequestResetAsync(host, user.Email);

        await CompleteResetAsync(host, ResetRequest(resetToken!));

        await Assert.ThrowsAsync<InvalidEmailVerificationTokenException>(() => CompleteEmailChangeAsync(host, changeToken));
    }

    [Fact]
    public async Task CompleteForgotPasswordAsync_WhenTheTokenIsActive_ReplacesThePasswordAndRevokesEverything()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        AuthSessionResult<TestUser> session = (await host.LoginAsync()).Session!;
        TestEnrolment enrolment = await host.EnrolAsync(user);
        AuthLoginResult<TestUser> login = await host.LoginAsync();
        string? token = await RequestResetAsync(host, user.Email);

        await CompleteResetAsync(host, ResetRequest(token!));

        Assert.True(await IsRevokedAsync(host, session.RefreshToken));
        await Assert.ThrowsAsync<InvalidTwoFactorChallengeException>(() => host.CompleteTwoFactorLoginAsync(login.Challenge!, enrolment.RecoveryCodes[0]));
        await Assert.ThrowsAsync<InvalidPasswordResetTokenException>(() => CompleteResetAsync(host, ResetRequest(token!, "Another-Password-7")));
        Assert.True((await host.LoginAsync(password: _newPassword)).RequiresTwoFactor);
    }

    [Fact]
    public async Task CompleteForgotPasswordAsync_WhenTheTokenIsUnknown_ThrowsInvalidPasswordResetToken()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();

        await Assert.ThrowsAsync<InvalidPasswordResetTokenException>(() => CompleteResetAsync(host, ResetRequest("unknown")));
    }

    [Fact]
    public async Task CompleteForgotPasswordAsync_WhenTheTokenHasExpired_ThrowsInvalidPasswordResetToken()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        string? token = await RequestResetAsync(host, user.Email);
        DateTimeOffset past = DateTimeOffset.UtcNow.AddMinutes(-1);

        await host.ExecuteAsync(database => database.PasswordResetTokens.ExecuteUpdateAsync(
            setters => setters.SetProperty(resetToken => resetToken.ExpiresAt, past),
            TestContext.Current.CancellationToken
        ));

        await Assert.ThrowsAsync<InvalidPasswordResetTokenException>(() => CompleteResetAsync(host, ResetRequest(token!)));
    }

    [Fact]
    public async Task CompleteForgotPasswordAsync_WhenTheConfirmationDiffers_ThrowsPasswordMismatch()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        string? token = await RequestResetAsync(host, user.Email);

        await Assert.ThrowsAsync<PasswordMismatchException>(() => CompleteResetAsync(host, ResetRequest(token!) with { ConfirmPassword = "Other-Password-1" }));
    }

    [Fact]
    public async Task CompleteForgotPasswordAsync_WhenTheNewPasswordIsTheCurrentOne_ThrowsPasswordReused()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        string? token = await RequestResetAsync(host, user.Email);

        await Assert.ThrowsAsync<PasswordReusedException>(() => CompleteResetAsync(host, ResetRequest(token!, CredentialsHost.Password)));
    }

    [Fact]
    public async Task CompleteForgotPasswordAsync_WhenEveryCommitLosesToAConflict_ThrowsConcurrentSessionUpdateAndLeavesTheTokenUnspent()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        string? token = await RequestResetAsync(host, user.Email);

        FailEachCommitAfterThePasswordUpdate(host);

        await Assert.ThrowsAsync<ConcurrentSessionUpdateException>(() => CompleteResetAsync(host, ResetRequest(token!)));

        host.Commands.Clear();

        await CompleteResetAsync(host, ResetRequest(token!));
        await host.LoginAsync(password: _newPassword);
    }

    [Fact]
    public async Task ChangePasswordAsync_WhenTheAccountIsLocked_ThrowsAccountLockedAndKeepsThePassword()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(3));
        TestUser user = await host.AddUserAsync();

        await host.SetLockoutAsync(user.Id, 3, DateTimeOffset.UtcNow.AddMinutes(15));

        await Assert.ThrowsAsync<AccountLockedException>(() => ChangeAsync(host, user, ChangeRequest()));

        await host.SetLockoutAsync(user.Id, 0);
        await host.LoginAsync();
    }

    [Fact]
    public async Task ChangePasswordAsync_WhenWrongPasswordsReachTheLimit_LocksTheAccountForTheCorrectPasswordToo()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(2));
        TestUser user = await host.AddUserAsync();

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => ChangeAsync(host, user, ChangeRequest("Wrong-Password-1")));
        await Assert.ThrowsAsync<InvalidCredentialsException>(() => ChangeAsync(host, user, ChangeRequest("Wrong-Password-2")));

        await Assert.ThrowsAsync<AccountLockedException>(() => ChangeAsync(host, user, ChangeRequest()));
    }

    [Fact]
    public async Task ChangePasswordAsync_WhenItCompletes_ClearsTheFailures()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(3));
        TestUser user = await host.AddUserAsync();

        await host.SetLockoutAsync(user.Id, 2);

        await ChangeAsync(host, user, ChangeRequest());

        Assert.Null(await host.GetLockoutAsync(user.Id));
    }

    [Fact]
    public async Task ChangePasswordAsync_WhenLockoutIsDisabled_CountsNoWrongPassword()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => ChangeAsync(host, user, ChangeRequest("Wrong-Password-1")));

        Assert.Null(await host.GetLockoutAsync(user.Id));
    }

    // A correct current password that fails for another reason gives back its own attempt and keeps the earlier failures.
    [Fact]
    public async Task ChangePasswordAsync_WhenTheNewPasswordIsTheCurrentOne_GivesTheAttemptBack()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(3));
        TestUser user = await host.AddUserAsync();

        await host.SetLockoutAsync(user.Id, 1);

        await Assert.ThrowsAsync<PasswordReusedException>(() => ChangeAsync(host, user, ChangeRequest(CredentialsHost.Password, CredentialsHost.Password, CredentialsHost.Password)));

        Assert.Equal(1, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ChangePasswordAsync_WhenTheCallerHoldsATransaction_ThrowsBeforeAnyStatement(bool ambient)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(3));
        TestUser user = await host.AddUserAsync();
        ChangePasswordRequest request = ChangeRequest();

        await host.AssertRefusedInTransactionAsync(ambient, nameof(IAuthPasswordService.ChangePasswordAsync), (IAuthPasswordService passwords)
            => passwords.ChangePasswordAsync(user.Identifier, request, null, TestContext.Current.CancellationToken));

        await host.LoginAsync();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RequestForgotPasswordAsync_WhenTheCallerHoldsATransaction_ThrowsBeforeAnyStatement(bool ambient)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        ForgotPasswordRequest request = new() { Email = user.Email };

        await host.AssertRefusedInTransactionAsync(ambient, nameof(IAuthPasswordService.RequestForgotPasswordAsync), (IAuthPasswordService passwords)
            => passwords.RequestForgotPasswordAsync(request, null, TestContext.Current.CancellationToken));

        Assert.Equal(0, await host.QueryAsync(database => database.PasswordResetTokens.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompleteForgotPasswordAsync_WhenTheCallerHoldsATransaction_ThrowsBeforeAnyStatement(bool ambient)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        string? token = await RequestResetAsync(host, user.Email);
        CompleteForgotPasswordRequest request = ResetRequest(token!, _newPassword);

        await host.AssertRefusedInTransactionAsync(ambient, nameof(IAuthPasswordService.CompleteForgotPasswordAsync), (IAuthPasswordService passwords)
            => passwords.CompleteForgotPasswordAsync(request, TestContext.Current.CancellationToken));

        await CompleteResetAsync(host, request);
        await host.LoginAsync(password: _newPassword);
    }

    // The password is changed once the transaction commits, so a failing clear of the failure count must not turn it into an error.
    [Fact]
    public async Task ChangePasswordAsync_WhenClearingTheFailuresFails_ChangesThePasswordAndKeepsTheFailures()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(5));
        TestUser user = await host.AddUserAsync();

        await host.SetLockoutAsync(user.Id, 2);

        host.Commands.Throw(
            sql => sql.StartsWith("DELETE FROM \"user_lockouts\"") && !sql.Contains("\"AccessFailedCount\""),
            TestDbException.Failure
        );

        await ChangeAsync(host, user, ChangeRequest());

        Assert.Equal(3, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
        await host.LoginAsync(password: _newPassword);
    }

    private static bool IsResetTokenInsert(string sql) => sql.StartsWith("INSERT INTO \"password_reset_tokens\"");

    private static bool IsPasswordUpdate(string sql) => sql.StartsWith("UPDATE \"users\"") && sql.Contains("SET \"Password\"");

    // A concurrent sign-in rehashes the password first, inside the same connection so SQLite's single writer cannot block it.
    private static void RewriteHashBeforeTheGuardedUpdate(CredentialsHost host, int times = int.MaxValue) => host.Commands.On(IsPasswordUpdate, async command =>
    {
        await using var rewrite = command.Connection!.CreateCommand();

        rewrite.Transaction = command.Transaction;
        rewrite.CommandText = "UPDATE \"users\" SET \"Password\" = 'rehashed'";

        await rewrite.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }, times);

    private static void FailEachCommitAfterThePasswordUpdate(CredentialsHost host) => host.Commands.On(IsPasswordUpdate, _ =>
    {
        host.Commits.FailNext(TestDbException.Conflict);

        return Task.CompletedTask;
    });

    private static ChangePasswordRequest ChangeRequest(
        string currentPassword = CredentialsHost.Password,
        string newPassword = _newPassword,
        string confirmPassword = _newPassword
    ) => new()
    {
        CurrentPassword = currentPassword,
        NewPassword = newPassword,
        ConfirmPassword = confirmPassword
    };

    private static CompleteForgotPasswordRequest ResetRequest(string token, string newPassword = _newPassword) => new()
    {
        Token = token,
        NewPassword = newPassword,
        ConfirmPassword = newPassword
    };

    private static Task<bool> IsRevokedAsync(CredentialsHost host, string refreshToken) => host.QueryAsync(database => database.UserSessions
        .Where(session => session.RefreshTokenHash == TokenHasher.Hash(refreshToken))
        .Select(session => session.IsRevoked)
        .SingleAsync(TestContext.Current.CancellationToken));

    private static Task ChangeAsync(CredentialsHost host, TestUser user, ChangePasswordRequest request, string? currentRefreshToken = null)
        => host.RunAsync((IAuthPasswordService passwords)
            => passwords.ChangePasswordAsync(user.Identifier, request, currentRefreshToken, TestContext.Current.CancellationToken));

    private static Task<string?> RequestResetAsync(CredentialsHost host, string email)
        => host.RunAsync((IAuthPasswordService passwords) => passwords.RequestForgotPasswordAsync(
            new ForgotPasswordRequest { Email = email },
            CredentialsHost.IpAddress,
            TestContext.Current.CancellationToken
        ));

    private static Task<string> RequestEmailChangeAsync(CredentialsHost host, TestUser user)
        => host.RunAsync((IAuthEmailService emails) => emails.RequestEmailChangeAsync(user.Identifier, "new@example.com", TestContext.Current.CancellationToken));

    private static Task CompleteEmailChangeAsync(CredentialsHost host, string token)
        => host.RunAsync((IAuthEmailService emails) => emails.CompleteEmailChangeAsync(
            new CompleteEmailVerificationRequest { Token = token },
            null,
            TestContext.Current.CancellationToken
        ));

    private static Task CompleteResetAsync(CredentialsHost host, CompleteForgotPasswordRequest request)
        => host.RunAsync((IAuthPasswordService passwords) => passwords.CompleteForgotPasswordAsync(request, TestContext.Current.CancellationToken));
}
