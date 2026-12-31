using System.Data.Common;
using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class AuthUserServiceTests
{
    private const string _newPassword = "Battery-Staple-42";

    private const string _userInsert = "INSERT INTO \"users\"";

    private const string _sessionInsert = "INSERT INTO \"user_sessions\"";

    private const string _challengeInsert = "INSERT INTO \"two_factor_challenges\"";

    [Fact]
    public async Task LoginAsync_WhenTheUsernameAndPasswordMatch_CreatesASession()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        AuthLoginResult<TestUser> result = await host.LoginAsync();

        UserSession session = await host.QueryAsync(database => database.UserSessions.SingleAsync(TestContext.Current.CancellationToken));

        Assert.False(result.RequiresTwoFactor);
        Assert.Null(result.Challenge);
        Assert.Equal(user.Identifier, result.User.Identifier);
        Assert.NotNull(result.Session);
        Assert.Equal(user.Id, session.UserId);
        Assert.Equal(TokenHasher.Hash(result.Session.RefreshToken), session.RefreshTokenHash);
        Assert.Equal(CredentialsHost.IpAddress, session.IpAddress);
        Assert.Equal(CredentialsHost.UserAgent, session.UserAgent);
        Assert.Equal(TestConfiguration.DefaultApp, Assert.Single(new JwtSecurityTokenHandler().ReadJwtToken(result.Session.AccessToken).Audiences));
    }

    [Fact]
    public async Task LoginAsync_WhenTheEmailIsGiven_SignsIn()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync("ada", "ada@example.com");

        AuthLoginResult<TestUser> result = await host.LoginAsync("ada@example.com");

        Assert.NotNull(result.Session);
    }

    [Fact]
    public async Task LoginAsync_WhenTheUserIsUnknown_ThrowsInvalidCredentials()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout());

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => host.LoginAsync("nobody"));

        Assert.Equal(0, await host.QueryAsync(database => database.UserLockouts.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task LoginAsync_WhenThePasswordIsWrong_ThrowsInvalidCredentialsAndCountsTheAttempt()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(5));
        TestUser user = await host.AddUserAsync();

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => host.LoginAsync(password: "Wrong-Password-1"));

        Assert.Equal(1, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
        Assert.Equal(0, await host.QueryAsync(database => database.UserSessions.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task LoginAsync_WhenFailuresReachTheLimit_LocksTheAccountForTheCorrectPasswordToo()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(3));
        TestUser user = await host.AddUserAsync();

        for (var i = 0; i < 3; i++)
        {
            await Assert.ThrowsAsync<InvalidCredentialsException>(() => host.LoginAsync(password: "Wrong-Password-1"));
        }

        AccountLockedException exception = await Assert.ThrowsAsync<AccountLockedException>(() => host.LoginAsync());

        Assert.True(exception.LockoutEnd > DateTimeOffset.UtcNow);
        Assert.Equal(3, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
    }

    [Fact]
    public async Task LoginAsync_WhenItSucceedsUnderTheLimit_ClearsTheFailures()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(3));
        TestUser user = await host.AddUserAsync();

        await host.SetLockoutAsync(user.Id, 2);

        await host.LoginAsync();

        Assert.Null(await host.GetLockoutAsync(user.Id));
    }

    // The session is committed before the clear, so a failing clear of the failure count must not turn the sign-in into an error.
    [Fact]
    public async Task LoginAsync_WhenClearingTheFailuresFails_SignsInAndKeepsTheFailures()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(5));
        TestUser user = await host.AddUserAsync();

        await host.SetLockoutAsync(user.Id, 2);

        host.Commands.Throw(
            sql => sql.StartsWith("DELETE FROM \"user_lockouts\"") && !sql.Contains("\"AccessFailedCount\""),
            TestDbException.Failure
        );

        AuthLoginResult<TestUser> result = await host.LoginAsync();

        Assert.NotNull(result.Session);
        Assert.Equal(3, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
    }

    [Fact]
    public async Task LoginAsync_WhenTheAccountIsDisabled_ThrowsAccountDisabledAndGivesTheAttemptBack()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(5));
        TestUser user = await host.AddUserAsync(isActive: false);

        await host.SetLockoutAsync(user.Id, 2);

        await Assert.ThrowsAsync<AccountDisabledException>(() => host.LoginAsync());

        Assert.Equal(2, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
    }

    [Fact]
    public async Task LoginAsync_WhenTheAccountIsDisabledAndThePasswordIsWrong_ThrowsInvalidCredentials()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync(isActive: false);

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => host.LoginAsync(password: "Wrong-Password-1"));
    }

    [Fact]
    public async Task LoginAsync_WhenTwoFactorIsEnabled_ReturnsAChallengeAndKeepsEarlierFailures()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(5));
        TestUser user = await host.AddUserAsync();

        await host.EnrolAsync(user);
        await host.SetLockoutAsync(user.Id, 2);

        AuthLoginResult<TestUser> result = await host.LoginAsync();

        TwoFactorChallenge challenge = await host.QueryAsync(database => database.TwoFactorChallenges.SingleAsync(TestContext.Current.CancellationToken));

        Assert.True(result.RequiresTwoFactor);
        Assert.Null(result.Session);
        Assert.Equal(TokenHasher.Hash(result.Challenge), challenge.TokenHash);
        Assert.Equal(CredentialsHost.IpAddress, challenge.RequestedIpAddress);
        Assert.True(challenge.IsActive);
        Assert.Equal(0, await host.QueryAsync(database => database.UserSessions.CountAsync(TestContext.Current.CancellationToken)));
        Assert.Equal(2, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
    }

    [Fact]
    public async Task LoginAsync_WhenANewChallengeIsIssued_RetiresTheActiveOne()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);

        AuthLoginResult<TestUser> first = await host.LoginAsync();
        AuthLoginResult<TestUser> second = await host.LoginAsync();

        await Assert.ThrowsAsync<InvalidTwoFactorChallengeException>(()
            => host.CompleteTwoFactorLoginAsync(first.Challenge!, enrolment.RecoveryCodes[0]));
        await host.CompleteTwoFactorLoginAsync(second.Challenge!, enrolment.RecoveryCodes[0]);
    }

    [Fact]
    public async Task LoginAsync_WhenSessionCreationFails_GivesTheAttemptBack()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(5));
        TestUser user = await host.AddUserAsync();

        await host.SetLockoutAsync(user.Id, 2);

        host.Commands.Throw(sql => sql.StartsWith(_sessionInsert), TestDbException.Failure);

        await Assert.ThrowsAsync<DbUpdateException>(() => host.LoginAsync());

        Assert.Equal(2, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
        Assert.Equal(0, await host.QueryAsync(database => database.UserSessions.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task LoginAsync_WhenEveryCommitLosesToAConflict_ThrowsConcurrentSessionUpdateAndGivesTheAttemptBack()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(5));
        TestUser user = await host.AddUserAsync();

        await host.SetLockoutAsync(user.Id, 2);

        FailEachCommitAfter(host, _sessionInsert);

        ConcurrentSessionUpdateException exception = await Assert.ThrowsAsync<ConcurrentSessionUpdateException>(() => host.LoginAsync());

        Assert.IsType<TestDbException>(exception.InnerException);
        Assert.Equal(3, host.Commits.Failed);
        Assert.Equal(2, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
        Assert.Equal(0, await host.QueryAsync(database => database.UserSessions.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task LoginAsync_WhenEveryChallengeCommitLosesToAConflict_ThrowsConcurrentSessionUpdate()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        await host.EnrolAsync(user);

        FailEachCommitAfter(host, _challengeInsert);

        await Assert.ThrowsAsync<ConcurrentSessionUpdateException>(() => host.LoginAsync());

        Assert.Equal(0, await host.QueryAsync(database => database.TwoFactorChallenges.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task LoginAsync_WhenOneCommitLosesToAConflict_RetriesAndCreatesOneSession()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(5));
        TestUser user = await host.AddUserAsync();

        await host.SetLockoutAsync(user.Id, 2);

        FailEachCommitAfter(host, _sessionInsert, 1);

        AuthLoginResult<TestUser> result = await host.LoginAsync();

        UserSession session = await host.QueryAsync(database => database.UserSessions.SingleAsync(TestContext.Current.CancellationToken));

        Assert.Equal(1, host.Commits.Failed);
        Assert.Equal(TokenHasher.Hash(result.Session!.RefreshToken), session.RefreshTokenHash);
        Assert.Null(await host.GetLockoutAsync(user.Id));
    }

    [Fact]
    public async Task LoginAsync_WhenThePasswordHashIsOutdated_SavesTheRehash()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        string outdatedHash = await SetOutdatedHashAsync(host, user);

        await host.LoginAsync();

        AssertRehashed(await StoredHashAsync(host, user), outdatedHash, user);
    }

    // CRED-3: the first attempt's save marks the user unchanged, so a retried commit must write the rehash again.
    [Fact]
    public async Task LoginAsync_WhenTheCommitWithTheRehashIsRetried_SavesTheRehash()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        string outdatedHash = await SetOutdatedHashAsync(host, user);

        FailEachCommitAfter(host, _sessionInsert, 1);

        await host.LoginAsync();

        Assert.Equal(1, host.Commits.Failed);
        AssertRehashed(await StoredHashAsync(host, user), outdatedHash, user);
    }

    [Fact]
    public async Task LoginAsync_WhenTheChallengeCommitWithTheRehashIsRetried_SavesTheRehash()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        await host.EnrolAsync(user);

        string outdatedHash = await SetOutdatedHashAsync(host, user);

        FailEachCommitAfter(host, _challengeInsert, 1);

        AuthLoginResult<TestUser> result = await host.LoginAsync();

        Assert.True(result.RequiresTwoFactor);
        Assert.Equal(1, host.Commits.Failed);
        AssertRehashed(await StoredHashAsync(host, user), outdatedHash, user);
    }

    // Fix 1: a change that commits after the password check but before the sign-in's transaction wins over the old password.
    [Fact]
    public async Task LoginAsync_WhenThePasswordChangesAfterTheCheck_ThrowsInvalidCredentialsAndGivesTheAttemptBack()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(5));
        TestUser user = await host.AddUserAsync();

        await host.SetLockoutAsync(user.Id, 2);

        ChangePasswordBefore(host, user, IsEnrolmentCheck);

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => host.LoginAsync());

        Assert.Equal(2, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
        Assert.Equal(0, await host.QueryAsync(database => database.UserSessions.CountAsync(TestContext.Current.CancellationToken)));
        await host.LoginAsync(password: _newPassword);
    }

    [Fact]
    public async Task LoginAsync_WhenThePasswordChangesAfterTheSignInCommitted_RevokesTheNewSession()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        AuthSessionResult<TestUser> session = (await host.LoginAsync()).Session!;

        await host.RunAsync((IAuthPasswordService passwords) => passwords.ChangePasswordAsync(
            user.Identifier,
            new ChangePasswordRequest { CurrentPassword = CredentialsHost.Password, NewPassword = _newPassword, ConfirmPassword = _newPassword },
            null,
            TestContext.Current.CancellationToken
        ));

        await Assert.ThrowsAsync<InvalidSessionException>(() => host.RunAsync((IAuthSessionService<TestUser> sessions)
            => sessions.RefreshSessionAsync(session.RefreshToken, host.CreateHttpContext(), TestContext.Current.CancellationToken)));
    }

    // Fix 1: a challenge committed after a password change would let the old password finish a sign-in.
    [Fact]
    public async Task LoginAsync_WhenThePasswordChangesBeforeTheChallengeCommits_LeavesNoUsableChallenge()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        await host.EnrolAsync(user);

        ChangePasswordBefore(host, user, IsEnrolmentCheck);

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => host.LoginAsync());

        Assert.Equal(0, await host.QueryAsync(database => database.TwoFactorChallenges
            .CountAsync(challenge => challenge.UsedAt == null, TestContext.Current.CancellationToken)));
    }

    // F3: two correct sign-ins read the outdated hash and both rehashed; the guard of the second matched no row and refused it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LoginAsync_WhenAConcurrentSignInCommitsItsRehashFirst_SignsInBoth(bool enrolled)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        if (enrolled)
        {
            await host.EnrolAsync(user);
        }

        string outdatedHash = await SetOutdatedHashAsync(host, user);
        Task<AuthLoginResult<TestUser>>? concurrent = null;

        // Runs the whole second sign-in after the first read and verified the hash, before the first one's guard.
        host.Commands.On(IsEnrolmentCheck, async _ =>
        {
            concurrent = host.LoginAsync();

            await concurrent;
        }, 1);

        AuthLoginResult<TestUser> result = await host.LoginAsync();
        AuthLoginResult<TestUser> other = await concurrent!;

        string storedHash = await StoredHashAsync(host, user);

        AssertRehashed(storedHash, outdatedHash, user);
        Assert.Equal(storedHash, result.User.Password);
        Assert.Equal(enrolled ? 2 : 0, await host.QueryAsync(database => database.TwoFactorChallenges.CountAsync(TestContext.Current.CancellationToken)));
        Assert.Equal(enrolled ? 0 : 2, await host.QueryAsync(database => database.UserSessions.CountAsync(TestContext.Current.CancellationToken)));
        Assert.Equal(enrolled, result.Challenge is not null);
        Assert.Equal(enrolled, other.Challenge is not null);
    }

    // Fix 2: the rehash of the old password must not overwrite the hash a concurrent change wrote.
    [Fact]
    public async Task LoginAsync_WhenAChangeRacesTheRehash_KeepsTheChangedPassword()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        await SetOutdatedHashAsync(host, user);

        ChangePasswordBefore(host, user, IsEnrolmentCheck);

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => host.LoginAsync());

        Assert.Equal(
            PasswordVerificationResult.Success,
            new PasswordHasher<TestUser>().VerifyHashedPassword(user, await StoredHashAsync(host, user), _newPassword)
        );
        await Assert.ThrowsAsync<InvalidCredentialsException>(() => host.LoginAsync());
        await host.LoginAsync(password: _newPassword);
    }

    // The guard runs once more on the hash a concurrent sign-in's rehash stored, so a password change after that rehash, before the
    // read of the stored hash or before the second guard, must still refuse the old password.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LoginAsync_WhenThePasswordChangesAfterAConcurrentRehash_ThrowsInvalidCredentials(bool beforeTheRead)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        string newPasswordHash = new PasswordHasher<TestUser>().HashPassword(user, _newPassword);
        Task<AuthLoginResult<TestUser>>? concurrent = null;

        await SetOutdatedHashAsync(host, user);

        host.Commands.On(IsEnrolmentCheck, async _ =>
        {
            concurrent = host.LoginAsync();

            await concurrent;
        }, 1);
        host.Commands.On(sql => sql.StartsWith("SELECT \"u\".\"Password\""), command =>
        {
            if (beforeTheRead)
                return RewriteHashAsync(command, newPasswordHash);

            host.Commands.On(IsPasswordGuardStatement, guard => RewriteHashAsync(guard, newPasswordHash), 1);

            return Task.CompletedTask;
        }, 1);

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => host.LoginAsync());

        Assert.NotNull((await concurrent!).Session);
        Assert.Equal(1, await host.QueryAsync(database => database.UserSessions.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LoginAsync_WhenTheIdentifierIsOneUsersEmailAndAnotherUsersUsername_SignsInTheEmailOwner(bool usernameOwnerFirst)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        string passwordHash = new PasswordHasher<TestUser>().HashPassword(null!, CredentialsHost.Password);
        TestUser usernameOwner = new() { Username = "shared@example.com", Email = "grace@example.com", Password = passwordHash };
        TestUser emailOwner = new() { Username = "ada", Email = "shared@example.com", Password = passwordHash };

        // Inserted directly, as concurrent registrations can leave them, since the registration check refuses the pair.
        await host.ExecuteAsync(async database =>
        {
            database.Users.Add(usernameOwnerFirst ? usernameOwner : emailOwner);
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);

            database.Users.Add(usernameOwnerFirst ? emailOwner : usernameOwner);
            await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        AuthLoginResult<TestUser> result = await host.LoginAsync("shared@example.com");

        Assert.Equal(emailOwner.Identifier, result.User.Identifier);
    }

    [Fact]
    public async Task LoginAsync_WhenTheStoredHashCannotBeRead_GivesTheAttemptBack()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(5));
        TestUser user = await host.AddUserAsync();

        await host.SetLockoutAsync(user.Id, 2);
        await host.ExecuteAsync(database => database.Users.ExecuteUpdateAsync(
            setters => setters.SetProperty(candidate => candidate.Password, "@@@@"),
            TestContext.Current.CancellationToken
        ));

        await Assert.ThrowsAsync<FormatException>(() => host.LoginAsync());

        Assert.Equal(2, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
    }

    // A provider that counts only changed rows reports 0 for the guard that rewrites the same hash, although it matched.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LoginAsync_WhenTheProviderReportsNoChangedRowForAnUnchangedHash_SignsIn(bool enrolled)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        if (enrolled)
        {
            await host.EnrolAsync(user);
        }

        host.AffectedRows.ReportZeroFor(command => IsPasswordGuard(command) && GuardKeepsTheHash(command));

        AuthLoginResult<TestUser> result = await host.LoginAsync();

        Assert.Equal(enrolled, result.RequiresTwoFactor);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LoginAsync_WhenTheProviderReportsNoRowForAChangedHashAfterAPasswordChange_ThrowsInvalidCredentials(bool enrolled)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        if (enrolled)
        {
            await host.EnrolAsync(user);
        }

        await SetOutdatedHashAsync(host, user);

        // A guard that writes a rehash reports a row whenever it matched one, so a report of none comes with a changed password.
        ChangePasswordBefore(host, user, IsEnrolmentCheck);
        host.AffectedRows.ReportZeroFor(IsPasswordGuard);

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => host.LoginAsync());
    }

    // A scope that lives across sign-ins, as in a Blazor circuit, keeps one service and one context for all of them.
    [Fact]
    public async Task LoginAsync_WhenOneScopeSignsInWrongRightAndWrong_CountsTheFailuresWithoutAConflict()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout());
        TestUser user = await host.AddUserAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthUserService<TestUser> users = scope.ServiceProvider.GetRequiredService<IAuthUserService<TestUser>>();

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => LoginInScopeAsync(host, users, "Wrong-Password-1"));
        await LoginInScopeAsync(host, users);
        await Assert.ThrowsAsync<InvalidCredentialsException>(() => LoginInScopeAsync(host, users, "Wrong-Password-1"));

        Assert.Equal(1, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
    }

    [Fact]
    public async Task LoginAsync_WhenAnotherScopeChangedThePassword_ChecksTheStoredOne()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout());
        TestUser user = await host.AddUserAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthUserService<TestUser> users = scope.ServiceProvider.GetRequiredService<IAuthUserService<TestUser>>();
        ChangePasswordRequest request = new() { CurrentPassword = CredentialsHost.Password, NewPassword = _newPassword, ConfirmPassword = _newPassword };

        await LoginInScopeAsync(host, users);

        await host.RunAsync((IAuthPasswordService passwords)
            => passwords.ChangePasswordAsync(user.Identifier, request, null, TestContext.Current.CancellationToken));

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => LoginInScopeAsync(host, users));
        await LoginInScopeAsync(host, users, _newPassword);
    }

    [Fact]
    public async Task LoginAsync_WhenItSucceeds_ReturnsATrackedUser()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthUserService<TestUser> users = scope.ServiceProvider.GetRequiredService<IAuthUserService<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();

        AuthLoginResult<TestUser> result = await LoginInScopeAsync(host, users);

        Assert.Equal(EntityState.Unchanged, database.Entry(result.User).State);
    }

    // As in 4.x, a user the scope already tracks is the instance returned, now with the values the package and others stored.
    [Fact]
    public async Task LoginAsync_WhenTheScopeTracksTheUser_ReturnsThatInstanceWithTheStoredValuesAndItsChangesSave()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        string outdatedHash = await SetOutdatedHashAsync(host, user);
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthUserService<TestUser> users = scope.ServiceProvider.GetRequiredService<IAuthUserService<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        TestUser tracked = await database.Users.SingleAsync(TestContext.Current.CancellationToken);

        await SetRoleElsewhereAsync(host, "Admin");

        AuthLoginResult<TestUser> result = await LoginInScopeAsync(host, users);
        string storedHash = await StoredHashAsync(host, user);

        Assert.Same(tracked, result.User);
        Assert.Same(tracked, result.Session!.User);
        Assert.Equal(EntityState.Unchanged, database.Entry(tracked).State);
        Assert.Equal("Admin", tracked.Role);
        Assert.NotEqual(outdatedHash, tracked.Password);
        Assert.Equal(storedHash, tracked.Password);
        Assert.Equal(storedHash, database.Entry(tracked).Property(candidate => candidate.Password).OriginalValue);

        tracked.Email = "changed@example.com";
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        TestUser stored = await host.QueryAsync(other => other.Users.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken));

        Assert.Equal("changed@example.com", stored.Email);
        Assert.Equal("Admin", stored.Role);
        Assert.Equal(storedHash, stored.Password);
    }

    [Fact]
    public async Task LoginAsync_WhenTheScopeTracksTheUserWithAPendingChange_KeepsTheChangeAndTakesTheOtherStoredValues()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthUserService<TestUser> users = scope.ServiceProvider.GetRequiredService<IAuthUserService<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        TestUser tracked = await database.Users.SingleAsync(TestContext.Current.CancellationToken);

        tracked.Role = "Moderator";
        await SetOutdatedHashAsync(host, user);

        AuthLoginResult<TestUser> result = await LoginInScopeAsync(host, users);
        string storedHash = await StoredHashAsync(host, user);

        Assert.Same(tracked, result.User);
        Assert.Equal(EntityState.Modified, database.Entry(tracked).State);
        Assert.Equal("Moderator", tracked.Role);
        Assert.Equal(storedHash, tracked.Password);

        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        TestUser stored = await host.QueryAsync(other => other.Users.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken));

        Assert.Equal("Moderator", stored.Role);
        Assert.Equal(storedHash, stored.Password);
    }

    // A consumer's query filter can hide the user from the scope's context; the user the package read is then attached instead.
    [Fact]
    public async Task LoginAsync_WhenTheScopesQueryHidesTheUser_ReturnsThePackagesCopyTrackedAndItsChangesSave()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthUserService<TestUser> users = scope.ServiceProvider.GetRequiredService<IAuthUserService<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();

        database.HideUsers = true;

        AuthLoginResult<TestUser> result = await LoginInScopeAsync(host, users);

        Assert.Equal(EntityState.Unchanged, database.Entry(result.User).State);

        result.User.Role = "Admin";
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        Assert.Equal("Admin", await host.QueryAsync(other => other.Users.Select(user => user.Role).SingleAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task LoginAsync_WhenTheScopeTracksTheUser_LeavesTheNewSessionOutOfItsSessions()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthUserService<TestUser> users = scope.ServiceProvider.GetRequiredService<IAuthUserService<TestUser>>();
        IAuthSessionService<TestUser> sessions = scope.ServiceProvider.GetRequiredService<IAuthSessionService<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        TestUser tracked = await database.Users.SingleAsync(TestContext.Current.CancellationToken);

        AuthLoginResult<TestUser> result = await LoginInScopeAsync(host, users);

        await sessions.RevokeSessionAsync(result.Session!.RefreshToken, TestContext.Current.CancellationToken);
        await database.Entry(tracked).Collection(candidate => candidate.Sessions).LoadAsync(TestContext.Current.CancellationToken);

        Assert.Equal(TokenHasher.Hash(result.Session.RefreshToken), Assert.Single(tracked.Sessions).RefreshTokenHash);
    }

    [Fact]
    public async Task LoginAsync_WhenThePasswordIsWrong_LeavesTheLockoutOutOfTheTrackedUser()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout());
        TestUser user = await host.AddUserAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthUserService<TestUser> users = scope.ServiceProvider.GetRequiredService<IAuthUserService<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        TestUser tracked = await database.Users.SingleAsync(TestContext.Current.CancellationToken);

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => LoginInScopeAsync(host, users, "Wrong-Password-1"));

        Assert.Null(tracked.Lockout);
        Assert.Equal(1, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
    }

    [Fact]
    public async Task LoginAsync_WhenTheHostIsNoConfiguredApplication_ThrowsUnknownApp()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Scoped());
        await host.AddUserAsync();

        await Assert.ThrowsAsync<UnknownAppException>(() => host.LoginAsync(httpContext: host.CreateHttpContext("unknown.example.com")));
    }

    [Fact]
    public async Task LoginAsync_WhenTheHostResolvesToAnApplication_ScopesTheSessionAndPermissionsToIt()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Scoped());
        await host.AddUserAsync(permissions: ["app:read", "admin:write", "APP:list"]);

        AuthLoginResult<TestUser> result = await host.LoginAsync(httpContext: host.CreateHttpContext("app.example.com"));

        JwtSecurityToken token = new JwtSecurityTokenHandler().ReadJwtToken(result.Session!.AccessToken);
        UserSession session = await host.QueryAsync(database => database.UserSessions.SingleAsync(TestContext.Current.CancellationToken));

        Assert.Equal("app", session.App);
        Assert.Equal("app", Assert.Single(token.Audiences));
        Assert.Equal(
            ["list", "read"],
            token.Claims.Where(claim => claim.Type is AuthClaimTypes.Permission).Select(claim => claim.Value).Order()
        );
    }

    [Fact]
    public async Task CompleteTwoFactorLoginAsync_WhenTheCodeIsCorrect_CreatesASessionAndClearsTheFailures()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(5));
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);
        AuthLoginResult<TestUser> login = await host.LoginAsync();

        await host.SetLockoutAsync(user.Id, 2);

        AuthSessionResult<TestUser> session = await host.CompleteTwoFactorLoginAsync(login.Challenge!, TotpCodes.Code(enrolment.Secret));

        TwoFactorChallenge challenge = await host.QueryAsync(database => database.TwoFactorChallenges.SingleAsync(TestContext.Current.CancellationToken));

        Assert.Equal(user.Identifier, session.User.Identifier);
        Assert.Equal(TokenHasher.Hash(session.RefreshToken), (await host.QueryAsync(database
            => database.UserSessions.SingleAsync(TestContext.Current.CancellationToken))).RefreshTokenHash);
        Assert.NotNull(challenge.UsedAt);
        Assert.Null(await host.GetLockoutAsync(user.Id));
    }

    [Fact]
    public async Task CompleteTwoFactorLoginAsync_WhenARecoveryCodeIsUsed_SpendsIt()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);

        AuthLoginResult<TestUser> first = await host.LoginAsync();

        await host.CompleteTwoFactorLoginAsync(first.Challenge!, enrolment.RecoveryCodes[0]);

        AuthLoginResult<TestUser> second = await host.LoginAsync();

        await Assert.ThrowsAsync<InvalidTwoFactorCodeException>(() => host.CompleteTwoFactorLoginAsync(second.Challenge!, enrolment.RecoveryCodes[0]));
        await host.CompleteTwoFactorLoginAsync(second.Challenge!, enrolment.RecoveryCodes[1]);
    }

    [Fact]
    public async Task CompleteTwoFactorLoginAsync_WhenTheCodeIsWrong_CountsTheAttemptAndKeepsTheChallenge()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(5));
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);
        AuthLoginResult<TestUser> login = await host.LoginAsync();

        await Assert.ThrowsAsync<InvalidTwoFactorCodeException>(() => host.CompleteTwoFactorLoginAsync(login.Challenge!, "000000-wrong"));

        UserLockout? lockout = await host.GetLockoutAsync(user.Id);

        Assert.Equal(1, lockout?.AccessFailedCount);
        await host.CompleteTwoFactorLoginAsync(login.Challenge!, TotpCodes.Code(enrolment.Secret));
    }

    [Fact]
    public async Task CompleteTwoFactorLoginAsync_WhenTheCodeWasAlreadyUsed_ThrowsInvalidTwoFactorCode()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);
        AuthLoginResult<TestUser> login = await host.LoginAsync();

        // The enrolment claimed the previous time step.
        await Assert.ThrowsAsync<InvalidTwoFactorCodeException>(()
            => host.CompleteTwoFactorLoginAsync(login.Challenge!, TotpCodes.Code(enrolment.Secret, -1)));
    }

    [Fact]
    public async Task CompleteTwoFactorLoginAsync_WhenWrongCodesReachTheLimit_LocksTheAccount()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(3));
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);
        AuthLoginResult<TestUser> login = await host.LoginAsync();

        for (var i = 0; i < 3; i++)
        {
            await Assert.ThrowsAsync<InvalidTwoFactorCodeException>(() => host.CompleteTwoFactorLoginAsync(login.Challenge!, "wrong"));
        }

        await Assert.ThrowsAsync<AccountLockedException>(() => host.CompleteTwoFactorLoginAsync(login.Challenge!, TotpCodes.Code(enrolment.Secret)));
    }

    [Fact]
    public async Task CompleteTwoFactorLoginAsync_WhenTheAccountIsLocked_ThrowsAccountLocked()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(3));
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);
        AuthLoginResult<TestUser> login = await host.LoginAsync();

        await host.SetLockoutAsync(user.Id, 3, DateTimeOffset.UtcNow.AddMinutes(15));

        await Assert.ThrowsAsync<AccountLockedException>(() => host.CompleteTwoFactorLoginAsync(login.Challenge!, TotpCodes.Code(enrolment.Secret)));
    }

    [Fact]
    public async Task CompleteTwoFactorLoginAsync_WhenTheChallengeIsUnknown_ThrowsInvalidTwoFactorChallenge()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);

        await Assert.ThrowsAsync<InvalidTwoFactorChallengeException>(() => host.CompleteTwoFactorLoginAsync("unknown", enrolment.RecoveryCodes[0]));
    }

    [Fact]
    public async Task CompleteTwoFactorLoginAsync_WhenTheChallengeHasExpired_ThrowsInvalidTwoFactorChallenge()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);
        AuthLoginResult<TestUser> login = await host.LoginAsync();

        DateTimeOffset past = DateTimeOffset.UtcNow.AddMinutes(-1);

        await host.ExecuteAsync(database => database.TwoFactorChallenges.ExecuteUpdateAsync(
            setters => setters.SetProperty(challenge => challenge.ExpiresAt, past),
            TestContext.Current.CancellationToken
        ));

        await Assert.ThrowsAsync<InvalidTwoFactorChallengeException>(() => host.CompleteTwoFactorLoginAsync(login.Challenge!, enrolment.RecoveryCodes[0]));
    }

    [Fact]
    public async Task CompleteTwoFactorLoginAsync_WhenTheChallengeWasCompleted_ThrowsInvalidTwoFactorChallenge()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);
        AuthLoginResult<TestUser> login = await host.LoginAsync();

        await host.CompleteTwoFactorLoginAsync(login.Challenge!, enrolment.RecoveryCodes[0]);

        await Assert.ThrowsAsync<InvalidTwoFactorChallengeException>(() => host.CompleteTwoFactorLoginAsync(login.Challenge!, enrolment.RecoveryCodes[1]));
    }

    [Fact]
    public async Task CompleteTwoFactorLoginAsync_WhenTheChallengeBelongsToAnotherApplication_ThrowsInvalidTwoFactorChallenge()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Scoped());
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);
        AuthLoginResult<TestUser> login = await host.LoginAsync(httpContext: host.CreateHttpContext("app.example.com"));

        await Assert.ThrowsAsync<InvalidTwoFactorChallengeException>(()
            => host.CompleteTwoFactorLoginAsync(login.Challenge!, enrolment.RecoveryCodes[0], host.CreateHttpContext("admin.example.com")));

        AuthSessionResult<TestUser> session = await host.CompleteTwoFactorLoginAsync(
            login.Challenge!,
            enrolment.RecoveryCodes[0],
            host.CreateHttpContext("app.example.com")
        );

        Assert.Equal("app", Assert.Single(new JwtSecurityTokenHandler().ReadJwtToken(session.AccessToken).Audiences));
    }

    [Fact]
    public async Task CompleteTwoFactorLoginAsync_WhenTheAccountWasDisabledSinceThePassword_ThrowsAccountDisabled()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);
        AuthLoginResult<TestUser> login = await host.LoginAsync();

        await host.ExecuteAsync(database => database.Users.ExecuteUpdateAsync(
            setters => setters.SetProperty(candidate => candidate.IsActive, false),
            TestContext.Current.CancellationToken
        ));

        await Assert.ThrowsAsync<AccountDisabledException>(() => host.CompleteTwoFactorLoginAsync(login.Challenge!, enrolment.RecoveryCodes[0]));
    }

    [Fact]
    public async Task CompleteTwoFactorLoginAsync_WhenTwoFactorWasDisabledSinceThePassword_ThrowsInvalidTwoFactorCode()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);
        AuthLoginResult<TestUser> login = await host.LoginAsync();

        await host.RunAsync((IAuthTwoFactorService<TestUser> twoFactor) => twoFactor.DisableAsync(user.Identifier, TestContext.Current.CancellationToken));

        await Assert.ThrowsAsync<InvalidTwoFactorCodeException>(() => host.CompleteTwoFactorLoginAsync(login.Challenge!, enrolment.RecoveryCodes[0]));
    }

    // Fix 1: a password change after the challenge was read must stop the old password's sign-in from finishing.
    [Fact]
    public async Task CompleteTwoFactorLoginAsync_WhenThePasswordChangesAfterTheChallengeIsRead_ThrowsInvalidCredentialsAndGivesTheAttemptBack()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(5));
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);
        AuthLoginResult<TestUser> login = await host.LoginAsync();

        await host.SetLockoutAsync(user.Id, 2);

        // The first enrolment read is the attempt reservation, made after the challenge and user are read.
        ChangePasswordBefore(host, user, sql => sql.StartsWith("SELECT") && sql.Contains("FROM \"user_two_factors\""));

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => host.CompleteTwoFactorLoginAsync(login.Challenge!, enrolment.RecoveryCodes[0]));

        Assert.Equal(2, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
        Assert.Equal(0, await host.QueryAsync(database => database.UserSessions.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task CompleteTwoFactorLoginAsync_WhenAnUnexpectedFailureHitsBeforeTheCodeIsChecked_GivesTheAttemptBack()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(5));
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);
        AuthLoginResult<TestUser> login = await host.LoginAsync();

        await host.SetLockoutAsync(user.Id, 2);

        host.Commands.Throw(sql => sql.StartsWith("UPDATE \"two_factor_challenges\""), () => new InvalidOperationException("Injected."), 1);

        await Assert.ThrowsAsync<InvalidOperationException>(() => host.CompleteTwoFactorLoginAsync(login.Challenge!, enrolment.RecoveryCodes[0]));

        Assert.Equal(2, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
    }

    [Fact]
    public async Task CompleteTwoFactorLoginAsync_WhenTheCodeIsWrong_KeepsTheAttemptCounted()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(5));
        TestUser user = await host.AddUserAsync();

        await host.EnrolAsync(user);

        AuthLoginResult<TestUser> login = await host.LoginAsync();

        await host.SetLockoutAsync(user.Id, 2);

        await Assert.ThrowsAsync<InvalidTwoFactorCodeException>(() => host.CompleteTwoFactorLoginAsync(login.Challenge!, "wrong"));

        Assert.Equal(3, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
    }

    [Fact]
    public async Task CompleteTwoFactorLoginAsync_WhenTheProviderReportsNoChangedRowForTheGuard_SignsIn()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);
        AuthLoginResult<TestUser> login = await host.LoginAsync();

        host.AffectedRows.ReportZeroFor(command => IsPasswordGuard(command) && GuardKeepsTheHash(command));

        await host.CompleteTwoFactorLoginAsync(login.Challenge!, enrolment.RecoveryCodes[0]);
    }

    [Fact]
    public async Task CompleteTwoFactorLoginAsync_WhenSessionCreationFails_LeavesTheCodeAndChallengeUnspentAndGivesTheAttemptBack()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(5));
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);
        AuthLoginResult<TestUser> login = await host.LoginAsync();
        string code = TotpCodes.Code(enrolment.Secret);

        await host.SetLockoutAsync(user.Id, 2);

        host.Commands.Throw(sql => sql.StartsWith(_sessionInsert), TestDbException.Failure, 1);

        await Assert.ThrowsAsync<DbUpdateException>(() => host.CompleteTwoFactorLoginAsync(login.Challenge!, code));

        Assert.Equal(2, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
        Assert.Null((await host.QueryAsync(database => database.TwoFactorChallenges.SingleAsync(TestContext.Current.CancellationToken))).UsedAt);

        await host.CompleteTwoFactorLoginAsync(login.Challenge!, code);
    }

    [Fact]
    public async Task CompleteTwoFactorLoginAsync_WhenEveryCommitLosesToAConflict_ThrowsConcurrentSessionUpdateAndGivesTheAttemptBack()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(5));
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);
        AuthLoginResult<TestUser> login = await host.LoginAsync();

        await host.SetLockoutAsync(user.Id, 2);

        FailEachCommitAfter(host, _sessionInsert);

        await Assert.ThrowsAsync<ConcurrentSessionUpdateException>(() => host.CompleteTwoFactorLoginAsync(login.Challenge!, enrolment.RecoveryCodes[0]));

        Assert.Equal(3, host.Commits.Failed);
        Assert.Equal(2, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
        Assert.Equal(0, await host.QueryAsync(database => database.UserSessions.CountAsync(TestContext.Current.CancellationToken)));

        host.Commands.Clear();

        await host.CompleteTwoFactorLoginAsync(login.Challenge!, enrolment.RecoveryCodes[0]);
    }

    [Fact]
    public async Task CompleteTwoFactorLoginAsync_WhenAConcurrentCompletionSpendsTheChallenge_ThrowsInvalidTwoFactorChallengeAndGivesTheAttemptBack()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(5));
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);
        AuthLoginResult<TestUser> login = await host.LoginAsync();

        await host.SetLockoutAsync(user.Id, 2);

        // The competing completion commits first, inside the same connection so SQLite's single writer cannot block it.
        host.Commands.On(sql => sql.StartsWith("UPDATE \"two_factor_challenges\""), async command =>
        {
            await using var spend = command.Connection!.CreateCommand();

            spend.Transaction = command.Transaction;
            spend.CommandText = "UPDATE \"two_factor_challenges\" SET \"UsedAt\" = 1";

            await spend.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }, 1);

        await Assert.ThrowsAsync<InvalidTwoFactorChallengeException>(() => host.CompleteTwoFactorLoginAsync(login.Challenge!, enrolment.RecoveryCodes[0]));

        Assert.Equal(2, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
        Assert.Equal(0, (await host.GetTwoFactorAsync(user.Id)).FailedAttempts);
        Assert.Equal(0, await host.QueryAsync(database => database.UserSessions.CountAsync(TestContext.Current.CancellationToken)));
    }

    // The scope read the challenge while another application owned it; the completion must judge the row as stored.
    [Fact]
    public async Task CompleteTwoFactorLoginAsync_WhenTheScopeTracksAStaleChallenge_SignsIn()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);
        AuthLoginResult<TestUser> login = await host.LoginAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthUserService<TestUser> users = scope.ServiceProvider.GetRequiredService<IAuthUserService<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        CompleteTwoFactorLoginRequest request = new() { Challenge = login.Challenge!, Code = TotpCodes.Code(enrolment.Secret) };

        string? app = (await host.QueryAsync(other => other.TwoFactorChallenges.SingleAsync(TestContext.Current.CancellationToken))).App;

        await SetChallengeAppAsync(host, "admin");
        await database.TwoFactorChallenges.SingleAsync(TestContext.Current.CancellationToken);
        await SetChallengeAppAsync(host, app);

        AuthSessionResult<TestUser> session = await users.CompleteTwoFactorLoginAsync(request, host.CreateHttpContext(), TestContext.Current.CancellationToken);

        Assert.Equal(user.Identifier, session.User.Identifier);
        Assert.Equal(EntityState.Unchanged, database.Entry(session.User).State);
    }

    [Fact]
    public async Task CreateUserAsync_WhenTheCredentialsAreFree_StoresAHashOfThePassword()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();

        TestUser created = await host.AddUserAsync();

        TestUser stored = await host.QueryAsync(database => database.Users.SingleAsync(TestContext.Current.CancellationToken));

        Assert.True(created.Id > 0);
        Assert.NotEqual(CredentialsHost.Password, stored.Password);
        Assert.Equal(PasswordVerificationResult.Success, new PasswordHasher<TestUser>().VerifyHashedPassword(stored, stored.Password, CredentialsHost.Password));
    }

    [Fact]
    public async Task CreateUserAsync_WhenTheUsernameIsTaken_ThrowsUsernameTaken()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync("ada", "ada@example.com");

        await Assert.ThrowsAsync<UsernameTakenException>(() => host.AddUserAsync("ada", "other@example.com"));
    }

    [Fact]
    public async Task CreateUserAsync_WhenTheEmailIsTaken_ThrowsEmailTaken()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync("ada", "ada@example.com");

        await Assert.ThrowsAsync<EmailTakenException>(() => host.AddUserAsync("grace", "ada@example.com"));
    }

    // A username that equals another account's email, or the reverse, would make one sign-in identifier match two accounts.
    [Theory]
    [InlineData("ada@example.com", "other@example.com", typeof(UsernameTakenException))]
    [InlineData("other", "ada", typeof(EmailTakenException))]
    public async Task CreateUserAsync_WhenACredentialEqualsAnotherAccountsOtherCredential_ThrowsTaken(
        string username,
        string email,
        Type exceptionType
    )
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync("ada", "ada@example.com");

        await Assert.ThrowsAsync(exceptionType, () => host.AddUserAsync(username, email));

        Assert.Equal(1, await host.QueryAsync(database => database.Users.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task RegisterAsync_WhenTheCredentialsAreFree_CreatesTheUserAndASession()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();

        AuthSessionResult<TestUser> result = await RegisterAsync(host, "ada", "ada@example.com");

        UserSession session = await host.QueryAsync(database => database.UserSessions.SingleAsync(TestContext.Current.CancellationToken));

        Assert.Equal("ada", result.User.Username);
        Assert.Equal(result.User.Id, session.UserId);
        Assert.Equal(TokenHasher.Hash(result.RefreshToken), session.RefreshTokenHash);
    }

    [Theory]
    [InlineData("ada", "other@example.com", typeof(UsernameTakenException))]
    [InlineData("grace", "ada@example.com", typeof(EmailTakenException))]
    [InlineData("ada@example.com", "other@example.com", typeof(UsernameTakenException))]
    [InlineData("grace", "ada", typeof(EmailTakenException))]
    public async Task RegisterAsync_WhenACredentialIsTaken_ThrowsAndWritesNothing(string username, string email, Type exceptionType)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync("ada", "ada@example.com");

        await Assert.ThrowsAsync(exceptionType, () => RegisterAsync(host, username, email));

        Assert.Equal(1, await host.QueryAsync(database => database.Users.CountAsync(TestContext.Current.CancellationToken)));
        Assert.Equal(0, await host.QueryAsync(database => database.UserSessions.CountAsync(TestContext.Current.CancellationToken)));
    }

    // F7: two registrations of one credential both passed the existence check, and the second insert's unique violation was a 500.
    [Theory]
    [InlineData("ada", "other@example.com", typeof(UsernameTakenException))]
    [InlineData("grace", "ada@example.com", typeof(EmailTakenException))]
    public async Task RegisterAsync_WhenAConcurrentRegistrationTookACredentialAfterTheCheck_ThrowsTakenAndWritesNothing(
        string username,
        string email,
        Type exceptionType
    )
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync("ada", "ada@example.com");

        host.PassUserExistenceChecks(2);

        await Assert.ThrowsAsync(exceptionType, () => RegisterAsync(host, username, email));

        Assert.Equal(1, await host.QueryAsync(database => database.Users.CountAsync(TestContext.Current.CancellationToken)));
        Assert.Equal(0, await host.QueryAsync(database => database.UserSessions.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Theory]
    [InlineData("ada", "other@example.com", typeof(UsernameTakenException))]
    [InlineData("grace", "ada@example.com", typeof(EmailTakenException))]
    public async Task CreateUserAsync_WhenAConcurrentRegistrationTookACredentialAfterTheCheck_ThrowsTaken(
        string username,
        string email,
        Type exceptionType
    )
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync("ada", "ada@example.com");

        host.PassUserExistenceChecks(2);

        await Assert.ThrowsAsync(exceptionType, () => host.AddUserAsync(username, email));

        Assert.Equal(1, await host.QueryAsync(database => database.Users.CountAsync(TestContext.Current.CancellationToken)));
    }

    // A provider that reports a unique violation without naming the index leaves the decision to a second existence check.
    [Theory]
    [InlineData("ada", "other@example.com", typeof(UsernameTakenException))]
    [InlineData("grace", "ada@example.com", typeof(EmailTakenException))]
    public async Task RegisterAsync_WhenTheProviderDoesNotNameTheViolatedIndex_ChecksTheStoredCredentialsAgain(
        string username,
        string email,
        Type exceptionType
    )
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync("ada", "ada@example.com");

        host.PassUserExistenceChecks(2);
        host.Commands.Throw(sql => sql.StartsWith(_userInsert), () => new TestDbException("23505"), 1);

        await Assert.ThrowsAsync(exceptionType, () => RegisterAsync(host, username, email));
    }

    [Fact]
    public async Task RegisterAsync_WhenAnUnnamedUniqueViolationLeavesBothCredentialsFree_ThrowsTheDatabaseFailure()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();

        host.Commands.Throw(sql => sql.StartsWith(_userInsert), () => new TestDbException("23505"), 1);

        DbUpdateException exception = await Assert.ThrowsAsync<DbUpdateException>(() => RegisterAsync(host, "ada", "ada@example.com"));

        Assert.Equal("23505", Assert.IsType<TestDbException>(exception.InnerException).SqlState);
    }

    [Fact]
    public async Task CreateUserAsync_WhenTheInsertFailsWithoutAUniqueViolation_ThrowsTheDatabaseFailure()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();

        host.Commands.Throw(sql => sql.StartsWith(_userInsert), TestDbException.Failure, 1);

        await Assert.ThrowsAsync<DbUpdateException>(() => host.AddUserAsync());
    }

    [Fact]
    public async Task RegisterAsync_WhenSessionCreationFails_RollsTheUserBack()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();

        host.Commands.Throw(sql => sql.StartsWith(_sessionInsert), TestDbException.Failure);

        await Assert.ThrowsAsync<DbUpdateException>(() => RegisterAsync(host, "ada", "ada@example.com"));

        Assert.Equal(0, await host.QueryAsync(database => database.Users.CountAsync(TestContext.Current.CancellationToken)));
    }

    // The strategy replays the whole unit, so the user and its dependents must be inserted again as the caller passed them.
    [Fact]
    public async Task RegisterAsync_WhenTheStrategyReplaysAFailedCommit_InsertsTheUserAndItsDependentsOnce()
    {
        await using CredentialsHost host = await StartRetryingAsync();
        TestUser user = new()
        {
            Username = "ada",
            Email = "ada@example.com",
            TwoFactor = new UserTwoFactor { Secret = "secret", RecoveryCodes = [new() { CodeHash = "first" }, new() { CodeHash = "second" }] }
        };
        HttpContext httpContext = host.CreateHttpContext();
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        FailOneCommitAfterTheSessionInsert(host);

        await host.RunAsync((IAuthUserService<TestUser> users) => users.RegisterAsync(user, CredentialsHost.Password, httpContext, cancellationToken));

        List<string> userInserts = host.Commands.Executed.Where(sql => sql.StartsWith(_userInsert)).ToList();

        Assert.Equal(1, host.Commits.Failed);
        Assert.Equal(2, userInserts.Count);
        Assert.All(userInserts, sql => Assert.DoesNotContain("\"Id\"", InsertedColumns(sql)));
        Assert.Equal(2, user.TwoFactor.RecoveryCodes.Count);
        Assert.Equal(1, await host.QueryAsync(database => database.Users.CountAsync(cancellationToken)));
        Assert.Equal(1, await host.QueryAsync(database => database.UserSessions.CountAsync(cancellationToken)));
        Assert.Equal(1, await host.QueryAsync(database => database.UserTwoFactors.CountAsync(twoFactor => twoFactor.UserId == user.Id, cancellationToken)));
        Assert.Equal(["first", "second"], await host.QueryAsync(database => database.TwoFactorRecoveryCodes
            .Select(code => code.CodeHash)
            .Order()
            .ToListAsync(cancellationToken)));
    }

    [Fact]
    public async Task RegisterAsync_WhenTheUsernameIsTaken_LeavesTheUserAndItsDependentsUntracked()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthUserService<TestUser> users = scope.ServiceProvider.GetRequiredService<IAuthUserService<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        TwoFactorRecoveryCode recoveryCode = new() { CodeHash = "first" };
        UserTwoFactor twoFactor = new() { Secret = "secret", RecoveryCodes = [recoveryCode] };
        TestUser user = new() { Username = "ada", Email = "other@example.com", TwoFactor = twoFactor };

        await Assert.ThrowsAsync<UsernameTakenException>(()
            => users.RegisterAsync(user, CredentialsHost.Password, host.CreateHttpContext(), TestContext.Current.CancellationToken));

        Assert.Equal(EntityState.Detached, database.Entry(user).State);
        Assert.Equal(EntityState.Detached, database.Entry(twoFactor).State);
        Assert.Equal(EntityState.Detached, database.Entry(recoveryCode).State);
    }

    [Fact]
    public async Task RegisterAsync_WhenItSucceeds_LeavesTheSessionOutOfTheUsersSessions()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = new() { Username = "ada", Email = "ada@example.com" };
        HttpContext httpContext = host.CreateHttpContext();

        await host.RunAsync((IAuthUserService<TestUser> users)
            => users.RegisterAsync(user, CredentialsHost.Password, httpContext, TestContext.Current.CancellationToken));

        Assert.Empty(user.Sessions);
        Assert.Equal(1, await host.QueryAsync(database => database.UserSessions.CountAsync(TestContext.Current.CancellationToken)));
    }

    // As 4.x, which added the user to the scope's context, the user is tracked with the navigations the consumer includes automatically.
    [Fact]
    public async Task CreateUserAsync_WhenTheUserBelongsToATenant_ReturnsItTrackedWithTheTenantWhoseChangesSave()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestTenant tenant = new() { Name = "Analytical Engines" };
        await host.ExecuteAsync(database =>
        {
            database.Tenants.Add(tenant);

            return database.SaveChangesAsync(TestContext.Current.CancellationToken);
        });
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthUserService<TestUser> users = scope.ServiceProvider.GetRequiredService<IAuthUserService<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        TestUser user = new() { Username = "ada", Email = "ada@example.com", TenantId = tenant.Id };

        TestUser created = await users.CreateUserAsync(user, CredentialsHost.Password, TestContext.Current.CancellationToken);

        Assert.Same(user, created);
        Assert.Equal(EntityState.Unchanged, database.Entry(user).State);
        Assert.NotNull(user.Tenant);
        Assert.Equal(EntityState.Unchanged, database.Entry(user.Tenant).State);

        user.Tenant.Name = "Difference Engines";
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        Assert.Equal("Difference Engines", (await host.QueryAsync(other => other.Tenants.SingleAsync(TestContext.Current.CancellationToken))).Name);
    }

    // Fix: the package inserts through a context of its own, so the scope's context must take the insert over as if it had saved it.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreateUserAsync_WhenTheScopeAddedTheUserFirst_LeavesItUnchangedWithItsKeyAndInsertsItOnce(bool pooled)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(pooled: pooled);
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthUserService<TestUser> users = scope.ServiceProvider.GetRequiredService<IAuthUserService<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        TestUser user = new() { Username = "ada", Email = "ada@example.com" };

        database.Users.Add(user);

        TestUser created = await users.CreateUserAsync(user, CredentialsHost.Password, TestContext.Current.CancellationToken);

        Assert.Same(user, created);
        Assert.True(user.Id > 0);
        Assert.Equal(EntityState.Unchanged, database.Entry(user).State);
        Assert.False(database.Entry(user).Property(candidate => candidate.Id).IsTemporary);

        user.Role = "Admin";
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        TestUser stored = await host.QueryAsync(other => other.Users.SingleAsync(TestContext.Current.CancellationToken));

        Assert.Equal(user.Id, stored.Id);
        Assert.Equal("Admin", stored.Role);
    }

    [Fact]
    public async Task CreateUserAsync_WhenTheScopeAddedTheUserAndTheUsernameIsTaken_LeavesItAddedAsTheScopeLeftIt()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync("ada", "ada@example.com");
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthUserService<TestUser> users = scope.ServiceProvider.GetRequiredService<IAuthUserService<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        TestUser user = new() { Username = "ada", Email = "other@example.com" };

        database.Users.Add(user);

        await Assert.ThrowsAsync<UsernameTakenException>(() => users.CreateUserAsync(user, CredentialsHost.Password, TestContext.Current.CancellationToken));

        Assert.Equal(0, user.Id);
        Assert.Equal(EntityState.Added, database.Entry(user).State);
        Assert.True(database.Entry(user).Property(candidate => candidate.Id).IsTemporary);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RegisterAsync_WhenTheScopeAddedTheUserAndItsDependentsFirst_LeavesThemUnchangedWithTheirKeysAndInsertsThemOnce(bool pooled)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(pooled: pooled);
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthUserService<TestUser> users = scope.ServiceProvider.GetRequiredService<IAuthUserService<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        TwoFactorRecoveryCode recoveryCode = new() { CodeHash = "first" };
        UserTwoFactor twoFactor = new() { Secret = "secret", RecoveryCodes = [recoveryCode] };
        TestUser user = new() { Username = "ada", Email = "ada@example.com", TwoFactor = twoFactor };

        database.Users.Add(user);

        AuthSessionResult<TestUser> result = await users.RegisterAsync(user, CredentialsHost.Password, host.CreateHttpContext(), cancellationToken);

        Assert.Same(user, result.User);
        Assert.True(user.Id > 0);
        Assert.Equal(user.Id, twoFactor.UserId);
        Assert.Equal(twoFactor.Id, recoveryCode.UserTwoFactorId);
        Assert.All<object>([user, twoFactor, recoveryCode], entity => Assert.Equal(EntityState.Unchanged, database.Entry(entity).State));
        Assert.Empty(database.ChangeTracker.Entries<UserSession>());

        await database.SaveChangesAsync(cancellationToken);

        Assert.Equal(1, await host.QueryAsync(other => other.Users.CountAsync(cancellationToken)));
        Assert.Equal(1, await host.QueryAsync(other => other.UserTwoFactors.CountAsync(candidate => candidate.UserId == user.Id, cancellationToken)));
        Assert.Equal(1, await host.QueryAsync(other => other.TwoFactorRecoveryCodes.CountAsync(cancellationToken)));
    }

    [Fact]
    public async Task RegisterAsync_WhenTheScopeAddedTheUserAndSessionCreationFails_LeavesItAddedSoTheScopeCanStillSaveIt()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthUserService<TestUser> users = scope.ServiceProvider.GetRequiredService<IAuthUserService<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        TestUser user = new() { Username = "ada", Email = "ada@example.com" };

        database.Users.Add(user);
        host.Commands.Throw(sql => sql.StartsWith(_sessionInsert), TestDbException.Failure, 1);

        await Assert.ThrowsAsync<DbUpdateException>(() => users.RegisterAsync(user, CredentialsHost.Password, host.CreateHttpContext(), cancellationToken));

        Assert.Equal(0, user.Id);
        Assert.Equal(EntityState.Added, database.Entry(user).State);
        Assert.Equal(0, await host.QueryAsync(other => other.Users.CountAsync(cancellationToken)));

        await database.SaveChangesAsync(cancellationToken);

        Assert.Equal(1, await host.QueryAsync(other => other.Users.CountAsync(cancellationToken)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LoginAsync_WhenTheCallerHoldsATransaction_ThrowsBeforeAnyStatement(bool ambient)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        HttpContext httpContext = host.CreateHttpContext();
        LoginRequest request = new() { Identifier = "ada", Password = CredentialsHost.Password };

        await host.AssertRefusedInTransactionAsync(ambient, nameof(IAuthUserService<TestUser>.LoginAsync), (IAuthUserService<TestUser> users)
            => users.LoginAsync(request, httpContext, TestContext.Current.CancellationToken));

        Assert.Equal(0, await host.QueryAsync(database => database.UserSessions.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompleteTwoFactorLoginAsync_WhenTheCallerHoldsATransaction_ThrowsBeforeAnyStatement(bool ambient)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);
        AuthLoginResult<TestUser> login = await host.LoginAsync();
        HttpContext httpContext = host.CreateHttpContext();
        CompleteTwoFactorLoginRequest request = new() { Challenge = login.Challenge!, Code = TotpCodes.Code(enrolment.Secret) };

        await host.AssertRefusedInTransactionAsync(
            ambient,
            nameof(IAuthUserService<TestUser>.CompleteTwoFactorLoginAsync),
            (IAuthUserService<TestUser> users) => users.CompleteTwoFactorLoginAsync(request, httpContext, TestContext.Current.CancellationToken)
        );

        Assert.Equal(0, (await host.GetTwoFactorAsync(user.Id)).FailedAttempts);
        await host.CompleteTwoFactorLoginAsync(login.Challenge!, request.Code);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreateUserAsync_WhenTheCallerHoldsATransaction_ThrowsBeforeAnyStatement(bool ambient)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = new() { Username = "ada", Email = "ada@example.com" };

        await host.AssertRefusedInTransactionAsync(ambient, nameof(IAuthUserService<TestUser>.CreateUserAsync), (IAuthUserService<TestUser> users)
            => users.CreateUserAsync(user, CredentialsHost.Password, TestContext.Current.CancellationToken));

        Assert.Equal(0, await host.QueryAsync(database => database.Users.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RegisterAsync_WhenTheCallerHoldsATransaction_ThrowsBeforeAnyStatement(bool ambient)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = new() { Username = "ada", Email = "ada@example.com" };
        HttpContext httpContext = host.CreateHttpContext();

        await host.AssertRefusedInTransactionAsync(ambient, nameof(IAuthUserService<TestUser>.RegisterAsync), (IAuthUserService<TestUser> users)
            => users.RegisterAsync(user, CredentialsHost.Password, httpContext, TestContext.Current.CancellationToken));

        Assert.Equal(0, await host.QueryAsync(database => database.Users.CountAsync(TestContext.Current.CancellationToken)));
    }

    // The previous design waited for the lock the caller's own update held; the check must refuse before the package's first statement.
    [Fact]
    public async Task LoginAsync_WhenTheScopesTransactionHoldsTheUserRow_ThrowsInsteadOfWaitingForTheLock()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthUserService<TestUser> users = scope.ServiceProvider.GetRequiredService<IAuthUserService<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();

        await using IDbContextTransaction transaction = await database.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);
        await database.Users.ExecuteUpdateAsync(setters => setters.SetProperty(user => user.Role, "Admin"), TestContext.Current.CancellationToken);

        Stopwatch elapsed = Stopwatch.StartNew();

        await Assert.ThrowsAsync<InvalidOperationException>(() => LoginInScopeAsync(host, users));

        Assert.True(elapsed.Elapsed < TimeSpan.FromSeconds(5), $"The refusal took {elapsed.Elapsed}.");
    }

    [Fact]
    public async Task LoginAsync_WhenTheScopesTransactionWasCommitted_SignsIn()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthUserService<TestUser> users = scope.ServiceProvider.GetRequiredService<IAuthUserService<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();

        await using (IDbContextTransaction transaction = await database.Database.BeginTransactionAsync(TestContext.Current.CancellationToken))
        {
            await database.Users.ExecuteUpdateAsync(setters => setters.SetProperty(user => user.Role, "Admin"), TestContext.Current.CancellationToken);
            await transaction.CommitAsync(TestContext.Current.CancellationToken);
        }

        AuthLoginResult<TestUser> result = await LoginInScopeAsync(host, users);

        Assert.Equal("Admin", result.User.Role);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task LoginAsync_WhenTheScopeHasAPendingInsert_LeavesItPendingAndUnsaved(bool wrongPassword, bool pooled)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(), pooled: pooled);
        await host.AddUserAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthUserService<TestUser> users = scope.ServiceProvider.GetRequiredService<IAuthUserService<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        TestUser pending = new() { Username = "grace", Email = "grace@example.com" };

        database.Users.Add(pending);

        if (wrongPassword)
        {
            await Assert.ThrowsAsync<InvalidCredentialsException>(() => LoginInScopeAsync(host, users, "Wrong-Password-1"));
        }
        else
        {
            await LoginInScopeAsync(host, users);
        }

        Assert.Equal(EntityState.Added, database.Entry(pending).State);
        Assert.Equal(["ada"], await host.QueryAsync(other => other.Users.Select(user => user.Username).ToListAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task LoginAsync_WhenTheScopeHasAPendingChangeToTheUser_SignsInWithoutSavingIt()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthUserService<TestUser> users = scope.ServiceProvider.GetRequiredService<IAuthUserService<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        TestUser tracked = await database.Users.SingleAsync(TestContext.Current.CancellationToken);

        tracked.Role = "Admin";

        await LoginInScopeAsync(host, users);

        Assert.Equal(EntityState.Modified, database.Entry(tracked).State);
        Assert.Equal("User", await host.QueryAsync(other => other.Users.Select(user => user.Role).SingleAsync(TestContext.Current.CancellationToken)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LoginAsync_WhenItSucceeds_ReturnsAUserWhoseChangesSaveWithTheScope(bool pooled)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(pooled: pooled);
        await host.AddUserAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthUserService<TestUser> users = scope.ServiceProvider.GetRequiredService<IAuthUserService<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();

        AuthLoginResult<TestUser> result = await LoginInScopeAsync(host, users);

        result.User.Role = "Admin";
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        Assert.Equal("Admin", await host.QueryAsync(other => other.Users.Select(user => user.Role).SingleAsync(TestContext.Current.CancellationToken)));
    }

    // F1: attaching the whole graph met the tenant the scope tracks and threw after the session had committed.
    [Theory]
    [InlineData("nothing")]
    [InlineData("tenant")]
    [InlineData("other-user")]
    public async Task LoginAsync_WhenTheScopeTracksTheTenantTheUserIncludes_ReturnsATrackedUserWhoseChangesSave(string through)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        await host.AddTenantAsync(user);
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthUserService<TestUser> users = scope.ServiceProvider.GetRequiredService<IAuthUserService<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        await CredentialsHost.TrackTenantAsync(database, through);

        AuthLoginResult<TestUser> result = await LoginInScopeAsync(host, users);

        await AssertTrackedAndSavableAsync(host, database, result.User);
    }

    [Theory]
    [InlineData("nothing")]
    [InlineData("tenant")]
    [InlineData("other-user")]
    public async Task CompleteTwoFactorLoginAsync_WhenTheScopeTracksTheTenantTheUserIncludes_ReturnsATrackedUserWhoseChangesSave(string through)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        await host.AddTenantAsync(user);
        TestEnrolment enrolment = await host.EnrolAsync(user);
        string challenge = (await host.LoginAsync()).Challenge!;
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthUserService<TestUser> users = scope.ServiceProvider.GetRequiredService<IAuthUserService<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        await CredentialsHost.TrackTenantAsync(database, through);
        CompleteTwoFactorLoginRequest request = new() { Challenge = challenge, Code = TotpCodes.Code(enrolment.Secret) };

        AuthSessionResult<TestUser> result = await users.CompleteTwoFactorLoginAsync(request, host.CreateHttpContext(), TestContext.Current.CancellationToken);

        Assert.NotNull((await ChallengeAsync(host)).UsedAt);
        await AssertTrackedAndSavableAsync(host, database, result.User);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompleteTwoFactorLoginAsync_WhenEveryStepRunsInAScopeThatTracksTheUser_LeavesEveryPackageRowOutOfIt(bool pooled)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(5), pooled: pooled);
        TestUser user = await host.AddUserAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IServiceProvider services = scope.ServiceProvider;
        TestDbContext database = services.GetRequiredService<TestDbContext>();
        IAuthUserService<TestUser> users = services.GetRequiredService<IAuthUserService<TestUser>>();
        IAuthTwoFactorService<TestUser> twoFactor = services.GetRequiredService<IAuthTwoFactorService<TestUser>>();
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        TestUser tracked = await database.Users.SingleAsync(cancellationToken);

        await TotpCodes.WaitForFreshStepAsync();

        AuthTwoFactorResult started = await twoFactor.BeginEnrolmentAsync(user.Identifier, "Tests", cancellationToken);
        await twoFactor.CompleteEnrolmentAsync(user.Identifier, TotpCodes.Code(started.Secret, -1), cancellationToken);
        await Assert.ThrowsAsync<InvalidCredentialsException>(() => LoginInScopeAsync(host, users, "Wrong-Password-1"));
        AuthLoginResult<TestUser> login = await LoginInScopeAsync(host, users);
        CompleteTwoFactorLoginRequest request = new() { Challenge = login.Challenge!, Code = TotpCodes.Code(started.Secret) };
        AuthSessionResult<TestUser> session = await users.CompleteTwoFactorLoginAsync(request, host.CreateHttpContext(), cancellationToken);
        await services.GetRequiredService<IAuthSessionService<TestUser>>().RefreshSessionAsync(session.RefreshToken, host.CreateHttpContext(), cancellationToken);

        Assert.All(database.ChangeTracker.Entries(), entry => Assert.IsType<TestUser>(entry.Entity));
        Assert.Same(tracked, Assert.Single(database.ChangeTracker.Entries()).Entity);
        Assert.Empty(tracked.Sessions);
        Assert.Null(tracked.Lockout);
        Assert.Null(tracked.TwoFactor);
    }

    [Fact]
    public async Task CompleteTwoFactorLoginAsync_WhenWrongTotpAndRecoveryCodesAreGiven_CountsEachOnTheEnrolment()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);
        AuthLoginResult<TestUser> login = await host.LoginAsync();

        await Assert.ThrowsAsync<InvalidTwoFactorCodeException>(() => host.CompleteTwoFactorLoginAsync(login.Challenge!, WrongTotp(enrolment)));

        Assert.Equal(1, (await host.GetTwoFactorAsync(user.Id)).FailedAttempts);

        await Assert.ThrowsAsync<InvalidTwoFactorCodeException>(() => host.CompleteTwoFactorLoginAsync(login.Challenge!, "not-a-recovery-code"));

        Assert.Equal(2, (await host.GetTwoFactorAsync(user.Id)).FailedAttempts);
    }

    // The guess is counted outside the completion's transaction, so the rollback that undoes the spent challenge keeps it.
    [Fact]
    public async Task CompleteTwoFactorLoginAsync_WhenTheCodeIsWrong_KeepsTheGuessCountedThroughTheRollback()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);
        AuthLoginResult<TestUser> login = await host.LoginAsync();

        await Assert.ThrowsAsync<InvalidTwoFactorCodeException>(() => host.CompleteTwoFactorLoginAsync(login.Challenge!, WrongTotp(enrolment)));

        Assert.Contains(host.Commands.Executed, sql => sql.StartsWith("UPDATE \"two_factor_challenges\" AS") && sql.Contains("SET \"UsedAt\""));
        Assert.Null((await ChallengeAsync(host)).UsedAt);
        Assert.Equal(1, (await host.GetTwoFactorAsync(user.Id)).FailedAttempts);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompleteTwoFactorLoginAsync_WhenTheFifthCodeIsWrong_RefusesEvenACorrectCodeForFifteenMinutes(bool lockoutEnabled)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(lockoutEnabled ? TestConfiguration.Lockout(10) : null);
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);
        AuthLoginResult<TestUser> login = await host.LoginAsync();

        for (var i = 0; i < AuthSessionDefaults.TwoFactorFailedAttempts - 1; i++)
        {
            await Assert.ThrowsAsync<InvalidTwoFactorCodeException>(() => host.CompleteTwoFactorLoginAsync(login.Challenge!, WrongTotp(enrolment)));
        }

        Assert.Null((await host.GetTwoFactorAsync(user.Id)).BlockedUntil);

        await Assert.ThrowsAsync<InvalidTwoFactorCodeException>(() => host.CompleteTwoFactorLoginAsync(login.Challenge!, "not-a-recovery-code"));

        UserTwoFactor blocked = await host.GetTwoFactorAsync(user.Id);

        Assert.Equal(AuthSessionDefaults.TwoFactorFailedAttempts, blocked.FailedAttempts);
        Assert.NotNull(blocked.BlockedUntil);
        Assert.InRange(blocked.BlockedUntil.Value - DateTimeOffset.UtcNow, TimeSpan.FromMinutes(14), TimeSpan.FromMinutes(15));

        AccountLockedException exception = await Assert.ThrowsAsync<AccountLockedException>(()
            => host.CompleteTwoFactorLoginAsync(login.Challenge!, TotpCodes.Code(enrolment.Secret)));

        Assert.Equal(blocked.BlockedUntil, exception.LockoutEnd);
        Assert.Equal(AuthSessionDefaults.TwoFactorFailedAttempts, (await host.GetTwoFactorAsync(user.Id)).FailedAttempts);
        Assert.Equal(lockoutEnabled ? 5 : null, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
        Assert.Null((await ChallengeAsync(host)).UsedAt);
        Assert.Equal(0, await host.QueryAsync(database => database.UserSessions.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task CompleteTwoFactorLoginAsync_WhenTheBlockHasExpired_StartsAFreshCountAndAcceptsACorrectCode()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);
        AuthLoginResult<TestUser> login = await host.LoginAsync();

        for (var i = 0; i < AuthSessionDefaults.TwoFactorFailedAttempts; i++)
        {
            await Assert.ThrowsAsync<InvalidTwoFactorCodeException>(() => host.CompleteTwoFactorLoginAsync(login.Challenge!, WrongTotp(enrolment)));
        }

        // Ages the block, as fifteen minutes passing would.
        await host.SetTwoFactorAttemptsAsync(user.Id, AuthSessionDefaults.TwoFactorFailedAttempts, DateTimeOffset.UtcNow.AddSeconds(-1));

        await Assert.ThrowsAsync<InvalidTwoFactorCodeException>(() => host.CompleteTwoFactorLoginAsync(login.Challenge!, WrongTotp(enrolment)));

        UserTwoFactor freshRun = await host.GetTwoFactorAsync(user.Id);

        Assert.Equal(1, freshRun.FailedAttempts);
        Assert.Null(freshRun.BlockedUntil);

        AuthSessionResult<TestUser> session = await host.CompleteTwoFactorLoginAsync(login.Challenge!, TotpCodes.Code(enrolment.Secret));

        Assert.Equal(user.Identifier, session.User.Identifier);
        Assert.Equal(0, (await host.GetTwoFactorAsync(user.Id)).FailedAttempts);
    }

    [Fact]
    public async Task CompleteTwoFactorLoginAsync_WhenACorrectCodeFollowsFourWrongOnes_SignsInAndResetsTheCount()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);
        AuthLoginResult<TestUser> login = await host.LoginAsync();

        for (var i = 0; i < AuthSessionDefaults.TwoFactorFailedAttempts - 1; i++)
        {
            await Assert.ThrowsAsync<InvalidTwoFactorCodeException>(() => host.CompleteTwoFactorLoginAsync(login.Challenge!, WrongTotp(enrolment)));
        }

        AuthSessionResult<TestUser> session = await host.CompleteTwoFactorLoginAsync(login.Challenge!, TotpCodes.Code(enrolment.Secret));

        UserTwoFactor twoFactor = await host.GetTwoFactorAsync(user.Id);

        Assert.Equal(user.Identifier, session.User.Identifier);
        Assert.Equal(0, twoFactor.FailedAttempts);
        Assert.Null(twoFactor.BlockedUntil);
    }

    // F2: each sign-in issues a new challenge, so a limit per challenge gave every sign-in five new guesses.
    [Fact]
    public async Task CompleteTwoFactorLoginAsync_WhenWrongCodesSpreadOverNewSignIns_CountsThemTogetherAndBlocks()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);

        for (var i = 0; i < AuthSessionDefaults.TwoFactorFailedAttempts; i++)
        {
            AuthLoginResult<TestUser> attempt = await host.LoginAsync();

            await Assert.ThrowsAsync<InvalidTwoFactorCodeException>(() => host.CompleteTwoFactorLoginAsync(attempt.Challenge!, WrongTotp(enrolment)));
        }

        AuthLoginResult<TestUser> login = await host.LoginAsync();

        await Assert.ThrowsAsync<AccountLockedException>(() => host.CompleteTwoFactorLoginAsync(login.Challenge!, TotpCodes.Code(enrolment.Secret)));
        await Assert.ThrowsAsync<AccountLockedException>(() => host.CompleteTwoFactorLoginAsync(login.Challenge!, enrolment.RecoveryCodes[0]));
    }

    // A completion that reserved its guess before concurrent wrong codes took the last ones and started the block is still checked.
    [Fact]
    public async Task CompleteTwoFactorLoginAsync_WhenConcurrentWrongCodesStartTheBlockAfterACorrectCodeReserved_SignsInAndResetsTheCount()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);
        AuthLoginResult<TestUser> login = await host.LoginAsync();

        await host.SetTwoFactorAttemptsAsync(user.Id, AuthSessionDefaults.TwoFactorFailedAttempts - 2);

        object blockedUntil = new DateTimeOffsetToBinaryConverter().ConvertToProvider(DateTimeOffset.UtcNow.AddMinutes(15))!;

        // The concurrent wrong codes settle while the completion runs, inside the same connection so SQLite's single writer
        // cannot block them.
        host.Commands.On(sql => sql.StartsWith("UPDATE \"two_factor_challenges\" AS") && sql.Contains("SET \"UsedAt\""), async command =>
        {
            await using DbCommand block = command.Connection!.CreateCommand();

            block.Transaction = command.Transaction;
            block.CommandText = $"UPDATE \"user_two_factors\" SET \"FailedAttempts\" = {AuthSessionDefaults.TwoFactorFailedAttempts}, \"BlockedUntil\" = {blockedUntil}";

            await block.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }, 1);

        AuthSessionResult<TestUser> session = await host.CompleteTwoFactorLoginAsync(login.Challenge!, TotpCodes.Code(enrolment.Secret));

        UserTwoFactor twoFactor = await host.GetTwoFactorAsync(user.Id);

        Assert.Equal(user.Identifier, session.User.Identifier);
        Assert.Equal(0, twoFactor.FailedAttempts);
        Assert.Null(twoFactor.BlockedUntil);
    }

    // The block after the last wrong code may fail to start; the next code must still be refused, and with an end.
    [Fact]
    public async Task CompleteTwoFactorLoginAsync_WhenEveryGuessIsTakenButNoBlockStarted_StartsItAndGivesTheAttemptBack()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(10));
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);
        AuthLoginResult<TestUser> login = await host.LoginAsync();

        await host.SetTwoFactorAttemptsAsync(user.Id, AuthSessionDefaults.TwoFactorFailedAttempts);

        AccountLockedException exception = await Assert.ThrowsAsync<AccountLockedException>(()
            => host.CompleteTwoFactorLoginAsync(login.Challenge!, TotpCodes.Code(enrolment.Secret)));

        Assert.Equal((await host.GetTwoFactorAsync(user.Id)).BlockedUntil, exception.LockoutEnd);
        Assert.InRange(exception.LockoutEnd - DateTimeOffset.UtcNow, TimeSpan.FromMinutes(14), TimeSpan.FromMinutes(15));
        Assert.Null(await host.GetLockoutAsync(user.Id));
        Assert.Equal(0, await host.QueryAsync(database => database.UserSessions.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompleteTwoFactorLoginAsync_WhenSessionCreationFails_GivesTheGuessBack(bool lockoutEnabled)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(lockoutEnabled ? TestConfiguration.Lockout(10) : null);
        TestUser user = await host.AddUserAsync();
        TestEnrolment enrolment = await host.EnrolAsync(user);
        AuthLoginResult<TestUser> login = await host.LoginAsync();

        await Assert.ThrowsAsync<InvalidTwoFactorCodeException>(() => host.CompleteTwoFactorLoginAsync(login.Challenge!, WrongTotp(enrolment)));

        host.Commands.Throw(sql => sql.StartsWith(_sessionInsert), TestDbException.Failure, 1);

        await Assert.ThrowsAsync<DbUpdateException>(() => host.CompleteTwoFactorLoginAsync(login.Challenge!, TotpCodes.Code(enrolment.Secret)));

        Assert.Equal(1, (await host.GetTwoFactorAsync(user.Id)).FailedAttempts);
        Assert.Equal(lockoutEnabled ? 1 : null, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
    }

    private static Task<AuthSessionResult<TestUser>> RegisterAsync(CredentialsHost host, string username, string email)
    {
        TestUser user = new() { Username = username, Email = email };
        HttpContext httpContext = host.CreateHttpContext();

        return host.RunAsync((IAuthUserService<TestUser> users)
            => users.RegisterAsync(user, CredentialsHost.Password, httpContext, TestContext.Current.CancellationToken));
    }

    private static Task<AuthLoginResult<TestUser>> LoginInScopeAsync(
        CredentialsHost host,
        IAuthUserService<TestUser> users,
        string password = CredentialsHost.Password
    )
    {
        LoginRequest request = new() { Identifier = "ada", Password = password };

        return users.LoginAsync(request, host.CreateHttpContext(), TestContext.Current.CancellationToken);
    }

    // A code ten time steps ahead, which no verification window accepts.
    private static string WrongTotp(TestEnrolment enrolment) => TotpCodes.Code(enrolment.Secret, 10);

    private static Task<TwoFactorChallenge> ChallengeAsync(CredentialsHost host)
        => host.QueryAsync(database => database.TwoFactorChallenges.SingleAsync(TestContext.Current.CancellationToken));

    private static Task<CredentialsHost> StartRetryingAsync() => CredentialsHost.StartAsync(
        configureSqlite: sqlite => sqlite.ExecutionStrategy(dependencies => new RetryingStrategy(dependencies))
    );

    // SQLite batches a save's statements into one command, so the session insert need not come first in it.
    private static void FailOneCommitAfterTheSessionInsert(CredentialsHost host) => host.Commands.On(sql => sql.Contains(_sessionInsert), _ =>
    {
        host.Commits.FailNext(TestDbException.Transient);

        return Task.CompletedTask;
    }, 1);

    private static Task SetRoleElsewhereAsync(CredentialsHost host, string role) => host.ExecuteAsync(database => database.Users
        .ExecuteUpdateAsync(setters => setters.SetProperty(candidate => candidate.Role, role), TestContext.Current.CancellationToken));

    private static Task SetChallengeAppAsync(CredentialsHost host, string? app) => host.ExecuteAsync(database => database.TwoFactorChallenges
        .ExecuteUpdateAsync(setters => setters.SetProperty(challenge => challenge.App, app), TestContext.Current.CancellationToken));

    // The column list of an INSERT INTO "users" statement, which names "Id" only when the insert carries a key of its own.
    private static string InsertedColumns(string sql)
    {
        int start = sql.IndexOf('(', _userInsert.Length);

        return sql[start..sql.IndexOf(')', start)];
    }

    private static bool IsPasswordGuard(DbCommand command)
        => command.CommandText.StartsWith("UPDATE \"users\"") && command.CommandText.Contains("SET \"Password\"");

    // The guard writes back the hash it verified when no rehash is due: its new and expected hashes are the same string.
    private static bool GuardKeepsTheHash(DbCommand command)
        => command.Parameters.Cast<DbParameter>().Select(parameter => parameter.Value).OfType<string>().Distinct().Count() is 1;

    private static bool IsPasswordGuardStatement(string sql) => sql.StartsWith("UPDATE \"users\"") && sql.Contains("SET \"Password\"");

    // A concurrent password change, inside the intercepted command's transaction so SQLite's single writer cannot block it.
    private static async Task RewriteHashAsync(DbCommand command, string passwordHash)
    {
        await using DbCommand rewrite = command.Connection!.CreateCommand();
        DbParameter parameter = rewrite.CreateParameter();

        parameter.ParameterName = "$password";
        parameter.Value = passwordHash;

        rewrite.Transaction = command.Transaction;
        rewrite.CommandText = "UPDATE \"users\" SET \"Password\" = $password";
        rewrite.Parameters.Add(parameter);

        await rewrite.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private static bool IsEnrolmentCheck(string sql) => sql.StartsWith("SELECT EXISTS") && sql.Contains("FROM \"user_two_factors\"");

    // A concurrent password change that commits just before the matching statement, from a scope of its own.
    // Writes the new hash as a concurrent password change does, without the change's own lockout bookkeeping, so the test sees only the
    // sign-in's attempt.
    private static void ChangePasswordBefore(CredentialsHost host, TestUser user, Func<string, bool> matches)
    {
        string newPasswordHash = new PasswordHasher<TestUser>().HashPassword(user, _newPassword);

        host.Commands.On(matches, _ => host.ExecuteAsync(database => database.Users
            .Where(candidate => candidate.Id == user.Id)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(candidate => candidate.Password, newPasswordHash),
                TestContext.Current.CancellationToken
            )), 1);
    }

    // Arms a failing commit each time the statement runs, so the transaction that wrote it loses to a conflict.
    private static void FailEachCommitAfter(CredentialsHost host, string statement, int times = int.MaxValue)
        => host.Commands.On(sql => sql.StartsWith(statement), _ =>
        {
            host.Commits.FailNext(TestDbException.Conflict);

            return Task.CompletedTask;
        }, times);

    // An Identity V2 hash verifies with SuccessRehashNeeded, so a sign-in rehashes it.
    private static async Task<string> SetOutdatedHashAsync(CredentialsHost host, TestUser user)
    {
        PasswordHasher<TestUser> hasher = new(Options.Create(new PasswordHasherOptions
        {
            CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV2
        }));
        string outdatedHash = hasher.HashPassword(user, CredentialsHost.Password);

        await host.ExecuteAsync(database => database.Users.ExecuteUpdateAsync(
            setters => setters.SetProperty(candidate => candidate.Password, outdatedHash),
            TestContext.Current.CancellationToken
        ));

        return outdatedHash;
    }

    private static Task<string> StoredHashAsync(CredentialsHost host, TestUser user) => host.QueryAsync(database => database.Users
        .Where(candidate => candidate.Id == user.Id)
        .Select(candidate => candidate.Password)
        .SingleAsync(TestContext.Current.CancellationToken));

    // The returned user and the tenant it includes are tracked as stored, as in 4.x, and changes to both save with the scope.
    private static async Task AssertTrackedAndSavableAsync(CredentialsHost host, TestDbContext database, TestUser user)
    {
        Assert.Equal(EntityState.Unchanged, database.Entry(user).State);
        Assert.Equal(1, await host.QueryAsync(other => other.UserSessions.CountAsync(TestContext.Current.CancellationToken)));

        Assert.Equal(EntityState.Unchanged, database.Entry(user.Tenant!).State);

        user.Role = "Admin";
        user.Tenant!.Name = "Difference Engines";
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        Assert.Equal(["Admin", "User"], await host.QueryAsync(other => other.Users
            .OrderBy(candidate => candidate.Id)
            .Select(candidate => candidate.Role)
            .ToListAsync(TestContext.Current.CancellationToken)));
        Assert.Equal("Difference Engines", (await host.QueryAsync(other => other.Tenants.SingleAsync(TestContext.Current.CancellationToken))).Name);
    }

    private static void AssertRehashed(string storedHash, string outdatedHash, TestUser user)
    {
        Assert.NotEqual(outdatedHash, storedHash);
        Assert.Equal(PasswordVerificationResult.Success, new PasswordHasher<TestUser>().VerifyHashedPassword(user, storedHash, CredentialsHost.Password));
    }
}
