using AlmightyShogun.AspNet.Core;
using System.Security.Cryptography;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class AuthSessionServiceTests
{
    private const string _tokenShape = "^[A-Za-z0-9_-]{22}\\.[A-Za-z0-9_-]{86}$";

    [Fact]
    public async Task RefreshSessionAsync_WhenTheTokenIsActive_RotatesIt()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        AuthSessionResult<TestUser> signedIn = (await host.LoginAsync()).Session!;

        AuthSessionResult<TestUser> refreshed = await RefreshAsync(host, signedIn.RefreshToken);

        UserSession session = await SingleSessionAsync(host);

        Assert.NotEqual(signedIn.RefreshToken, refreshed.RefreshToken);
        Assert.Equal(user.Identifier, refreshed.User.Identifier);
        Assert.Equal(TokenHasher.Hash(refreshed.RefreshToken), session.RefreshTokenHash);
        Assert.Equal(TokenHasher.Hash(signedIn.RefreshToken), session.PreviousRefreshTokenHash);
        Assert.Equal(user.Identifier.ToString(), new JwtSecurityTokenHandler().ReadJwtToken(refreshed.AccessToken).Claims
            .Single(claim => claim.Type is AuthClaimTypes.UserId).Value);
    }

    [Fact]
    public async Task RefreshSessionAsync_WhenTheTokenIsUnknown_ThrowsInvalidSession()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();

        await Assert.ThrowsAsync<InvalidSessionException>(() => RefreshAsync(host, "unknown"));
    }

    [Fact]
    public async Task RefreshSessionAsync_WhenTheSessionIsRevoked_ThrowsInvalidSession()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        AuthSessionResult<TestUser> signedIn = (await host.LoginAsync()).Session!;

        await RevokeAsync(host, signedIn.RefreshToken);

        await Assert.ThrowsAsync<InvalidSessionException>(() => RefreshAsync(host, signedIn.RefreshToken));
    }

    [Fact]
    public async Task RefreshSessionAsync_WhenTheSessionHasExpired_ThrowsInvalidSession()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        AuthSessionResult<TestUser> signedIn = (await host.LoginAsync()).Session!;
        DateTimeOffset past = DateTimeOffset.UtcNow.AddMinutes(-1);

        await host.ExecuteAsync(database => database.UserSessions.ExecuteUpdateAsync(
            setters => setters.SetProperty(session => session.ExpiresAt, past),
            TestContext.Current.CancellationToken
        ));

        await Assert.ThrowsAsync<InvalidSessionException>(() => RefreshAsync(host, signedIn.RefreshToken));
    }

    [Fact]
    public async Task RefreshSessionAsync_WhenTheSessionBelongsToAnotherApplication_ThrowsInvalidSession()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Scoped());
        await host.AddUserAsync();
        AuthSessionResult<TestUser> signedIn = (await host.LoginAsync(httpContext: host.CreateHttpContext("app.example.com"))).Session!;

        await Assert.ThrowsAsync<InvalidSessionException>(() => RefreshAsync(host, signedIn.RefreshToken, host.CreateHttpContext("admin.example.com")));

        AuthSessionResult<TestUser> refreshed = await RefreshAsync(host, signedIn.RefreshToken, host.CreateHttpContext("app.example.com"));

        Assert.Equal("app", Assert.Single(new JwtSecurityTokenHandler().ReadJwtToken(refreshed.AccessToken).Audiences));
    }

    [Fact]
    public async Task RefreshSessionAsync_WhenTheSessionIsPastItsAbsoluteLifetime_ThrowsInvalidSession()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(new Dictionary<string, string?>
        {
            ["AuthCredentials:AbsoluteSessionLifetimeDays"] = "10"
        });
        await host.AddUserAsync();
        AuthSessionResult<TestUser> signedIn = (await host.LoginAsync()).Session!;
        DateTimeOffset createdAt = DateTimeOffset.UtcNow.AddDays(-10);

        await host.ExecuteAsync(database => database.UserSessions.ExecuteUpdateAsync(
            setters => setters.SetProperty(session => session.CreatedAt, createdAt),
            TestContext.Current.CancellationToken
        ));

        await Assert.ThrowsAsync<InvalidSessionException>(() => RefreshAsync(host, signedIn.RefreshToken));
    }

    [Fact]
    public async Task RefreshSessionAsync_WhenTheAbsoluteLifetimeIsNear_CapsTheNewExpiryToIt()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(new Dictionary<string, string?>
        {
            ["AuthCredentials:AbsoluteSessionLifetimeDays"] = "10"
        });
        await host.AddUserAsync();
        AuthSessionResult<TestUser> signedIn = (await host.LoginAsync()).Session!;
        DateTimeOffset createdAt = DateTimeOffset.UtcNow.AddDays(-8);

        await host.ExecuteAsync(database => database.UserSessions.ExecuteUpdateAsync(
            setters => setters.SetProperty(session => session.CreatedAt, createdAt),
            TestContext.Current.CancellationToken
        ));

        await RefreshAsync(host, signedIn.RefreshToken);

        Assert.Equal(createdAt.AddDays(10), (await SingleSessionAsync(host)).ExpiresAt, TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task RefreshSessionAsync_WhenTheAccountIsDisabled_ThrowsAccountDisabled()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        AuthSessionResult<TestUser> signedIn = (await host.LoginAsync()).Session!;

        await host.ExecuteAsync(database => database.Users.ExecuteUpdateAsync(
            setters => setters.SetProperty(user => user.IsActive, false),
            TestContext.Current.CancellationToken
        ));

        await Assert.ThrowsAsync<AccountDisabledException>(() => RefreshAsync(host, signedIn.RefreshToken));
    }

    [Fact]
    public async Task RefreshSessionAsync_WhenThePreviousTokenIsReusedWithinTheGrace_RefusesItWithoutRevoking()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        AuthSessionResult<TestUser> signedIn = (await host.LoginAsync()).Session!;
        AuthSessionResult<TestUser> refreshed = await RefreshAsync(host, signedIn.RefreshToken);

        await Assert.ThrowsAsync<InvalidSessionException>(() => RefreshAsync(host, signedIn.RefreshToken));

        await RefreshAsync(host, refreshed.RefreshToken);
    }

    [Fact]
    public async Task RefreshSessionAsync_WhenThePreviousTokenIsReusedAfterTheGrace_RevokesEverySessionOfTheUser()
    {
        RecordingLogger<AuthSessionService<TestUser>> logger = new();

        await using CredentialsHost host = await CredentialsHost.StartAsync(configureServices: services => services
            .AddSingleton<ILogger<AuthSessionService<TestUser>>>(logger));
        await host.AddUserAsync();
        await host.AddUserAsync("grace");
        AuthSessionResult<TestUser> signedIn = (await host.LoginAsync()).Session!;
        await host.LoginAsync();
        AuthSessionResult<TestUser> otherUser = (await host.LoginAsync("grace")).Session!;

        await RefreshAsync(host, signedIn.RefreshToken);
        await AgeLastActivityAsync(host);

        await Assert.ThrowsAsync<InvalidSessionException>(() => RefreshAsync(host, signedIn.RefreshToken));

        List<UserSession> sessions = await host.QueryAsync(database => database.UserSessions.ToListAsync(TestContext.Current.CancellationToken));
        UserSession otherUserSession = sessions.Single(session => session.RefreshTokenHash == TokenHasher.Hash(otherUser.RefreshToken));

        Assert.Equal(2, sessions.Count(session => session.UserId != otherUserSession.UserId));
        Assert.All(sessions.Where(session => session.UserId != otherUserSession.UserId), session => Assert.True(session.IsRevoked));
        Assert.False(otherUserSession.IsRevoked);
        Assert.All(sessions, session => Assert.Null(session.PreviousRefreshTokenHash));
        Assert.Contains(logger.Entries, entry => entry.Level is LogLevel.Warning);
    }

    [Fact]
    public async Task RefreshSessionAsync_WhenTheReuseRevocationsKeepConflicting_LogsAnErrorAndRefusesTheToken()
    {
        RecordingLogger<AuthSessionService<TestUser>> logger = new();

        await using CredentialsHost host = await CredentialsHost.StartAsync(configureServices: services => services
            .AddSingleton<ILogger<AuthSessionService<TestUser>>>(logger));
        await host.AddUserAsync();
        AuthSessionResult<TestUser> signedIn = (await host.LoginAsync()).Session!;
        AuthSessionResult<TestUser> refreshed = await RefreshAsync(host, signedIn.RefreshToken);

        await AgeLastActivityAsync(host);

        host.Commands.Throw(sql => sql.StartsWith("UPDATE \"user_sessions\"") && sql.Contains("SET \"IsRevoked\""), TestDbException.Conflict);

        await Assert.ThrowsAsync<InvalidSessionException>(() => RefreshAsync(host, signedIn.RefreshToken));

        Assert.Contains(logger.Entries, entry => entry.Level is LogLevel.Error && entry.Exception is TestDbException);
        Assert.False((await SingleSessionAsync(host)).IsRevoked);

        host.Commands.Clear();

        await RefreshAsync(host, refreshed.RefreshToken);
    }

    [Fact]
    public async Task RefreshSessionAsync_WhenARotationConflictsWithAConcurrentRefresh_ThrowsInvalidSession()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        AuthSessionResult<TestUser> signedIn = (await host.LoginAsync()).Session!;

        host.Commands.Throw(IsRotation, TestDbException.Conflict, 1);

        await Assert.ThrowsAsync<InvalidSessionException>(() => RefreshAsync(host, signedIn.RefreshToken));
    }

    [Fact]
    public async Task RefreshSessionAsync_WhenAConcurrentRefreshRotatedFirst_ThrowsInvalidSession()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        AuthSessionResult<TestUser> signedIn = (await host.LoginAsync()).Session!;

        // The competing rotation commits first, inside the same connection so SQLite's single writer cannot block it.
        host.Commands.On(IsRotation, async command =>
        {
            await using var rotate = command.Connection!.CreateCommand();

            rotate.Transaction = command.Transaction;
            rotate.CommandText = "UPDATE \"user_sessions\" SET \"RefreshTokenHash\" = 'rotated'";

            await rotate.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }, 1);

        await Assert.ThrowsAsync<InvalidSessionException>(() => RefreshAsync(host, signedIn.RefreshToken));
    }

    [Fact]
    public async Task RefreshSessionAsync_WhenOneRotationIsADeadlockVictim_StartsOverAndRotates()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        AuthSessionResult<TestUser> signedIn = (await host.LoginAsync()).Session!;

        host.Commands.Throw(IsRotation, TestDbException.Deadlock, 1);

        AuthSessionResult<TestUser> refreshed = await RefreshAsync(host, signedIn.RefreshToken);

        Assert.Equal(TokenHasher.Hash(refreshed.RefreshToken), (await SingleSessionAsync(host)).RefreshTokenHash);
    }

    [Fact]
    public async Task RefreshSessionAsync_WhenEveryRotationIsADeadlockVictim_ThrowsConcurrentSessionUpdateAndLeavesTheTokenUnrotated()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        AuthSessionResult<TestUser> signedIn = (await host.LoginAsync()).Session!;

        host.Commands.Throw(IsRotation, TestDbException.Deadlock);

        ConcurrentSessionUpdateException exception = await Assert.ThrowsAsync<ConcurrentSessionUpdateException>(()
            => RefreshAsync(host, signedIn.RefreshToken));

        Assert.IsType<TestDbException>(exception.InnerException);
        Assert.Equal(TokenHasher.Hash(signedIn.RefreshToken), (await SingleSessionAsync(host)).RefreshTokenHash);

        host.Commands.Clear();

        await RefreshAsync(host, signedIn.RefreshToken);
    }

    [Fact]
    public async Task RevokeSessionAsync_WhenTheTokenIsActive_RevokesOnlyThatSessionAndKeepsItsReplayRecord()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        AuthSessionResult<TestUser> first = (await host.LoginAsync()).Session!;
        AuthSessionResult<TestUser> second = (await host.LoginAsync()).Session!;
        AuthSessionResult<TestUser> rotated = await RefreshAsync(host, first.RefreshToken);

        await RevokeAsync(host, rotated.RefreshToken);

        UserSession revoked = await host.QueryAsync(database => database.UserSessions
            .SingleAsync(session => session.RefreshTokenHash == TokenHasher.Hash(rotated.RefreshToken), TestContext.Current.CancellationToken));

        Assert.True(revoked.IsRevoked);
        Assert.Equal(TokenHasher.Hash(first.RefreshToken), revoked.PreviousRefreshTokenHash);
        await RefreshAsync(host, second.RefreshToken);
    }

    [Fact]
    public async Task RevokeSessionAsync_WhenTheTokenIsUnknown_DoesNothing()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        await host.LoginAsync();

        await RevokeAsync(host, "unknown");

        Assert.False((await SingleSessionAsync(host)).IsRevoked);
    }

    [Fact]
    public async Task CreateSessionAsync_WhenCalled_StoresTheHashAndTruncatedClientDetailsAndDeletesExpiredSessions()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        AuthSessionResult<TestUser> expired = (await host.LoginAsync()).Session!;
        DateTimeOffset past = DateTimeOffset.UtcNow.AddMinutes(-1);
        ClientContext client = new() { IpAddress = new string('1', 60), UserAgent = new string('a', 600) };

        await host.ExecuteAsync(database => database.UserSessions.ExecuteUpdateAsync(
            setters => setters.SetProperty(session => session.ExpiresAt, past),
            TestContext.Current.CancellationToken
        ));

        AuthSessionResult<TestUser> created = await host.RunAsync((IAuthSessionService<TestUser> sessions) => sessions.CreateSessionAsync(
            user,
            null,
            client,
            TestContext.Current.CancellationToken
        ));

        UserSession session = await SingleSessionAsync(host);

        Assert.NotEqual(TokenHasher.Hash(expired.RefreshToken), session.RefreshTokenHash);
        Assert.Equal(TokenHasher.Hash(created.RefreshToken), session.RefreshTokenHash);
        Assert.Equal(45, session.IpAddress?.Length);
        Assert.Equal(512, session.UserAgent?.Length);
        Assert.Null(session.App);
    }

    [Theory]
    [InlineData("5", 5)]
    [InlineData("", 30)]
    public async Task CreateSessionAsync_WhenTheAbsoluteLifetimeIsSetOrRemoved_ExpiresAtTheEarlierOfItAndTheRefreshWindow(
        string absoluteLifetimeDays,
        int expectedDays
    )
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(new Dictionary<string, string?>
        {
            ["Auth:RefreshTokenDays"] = "30",
            ["AuthCredentials:AbsoluteSessionLifetimeDays"] = absoluteLifetimeDays
        });
        await host.AddUserAsync();

        await host.LoginAsync();

        UserSession session = await SingleSessionAsync(host);

        Assert.Equal(session.CreatedAt.AddDays(expectedDays), session.ExpiresAt, TimeSpan.FromSeconds(5));
    }

    // Rotations are bulk updates, so a session the scope still tracked would carry a stale concurrency token into the delete.
    [Fact]
    public async Task CreateSessionAsync_WhenAnEarlierSessionOfTheScopeWasRotatedAndExpired_DeletesItAndTracksNoSession()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthSessionService<TestUser> sessions = scope.ServiceProvider.GetRequiredService<IAuthSessionService<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        ClientContext client = new() { IpAddress = CredentialsHost.IpAddress, UserAgent = CredentialsHost.UserAgent };
        DateTimeOffset past = DateTimeOffset.UtcNow.AddMinutes(-1);

        AuthSessionResult<TestUser> first = await sessions.CreateSessionAsync(user, TestConfiguration.DefaultApp, client, TestContext.Current.CancellationToken);

        Assert.Empty(database.ChangeTracker.Entries<UserSession>());

        await RefreshAsync(host, first.RefreshToken);

        await host.ExecuteAsync(other => other.UserSessions.ExecuteUpdateAsync(
            setters => setters.SetProperty(session => session.ExpiresAt, past),
            TestContext.Current.CancellationToken
        ));

        AuthSessionResult<TestUser> second = await sessions.CreateSessionAsync(user, TestConfiguration.DefaultApp, client, TestContext.Current.CancellationToken);

        UserSession stored = await SingleSessionAsync(host);

        Assert.Equal(TokenHasher.Hash(second.RefreshToken), stored.RefreshTokenHash);
        Assert.Empty(database.ChangeTracker.Entries<UserSession>());
    }

    // The marker sits past the 512th character, so the parser can only report it when it reads more than that.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CreateSessionAsync_WhenTheUserAgentIsLong_StoresAndParsesOnlyItsFirst512Characters(bool markerFirst)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        ClientContext client = new() { IpAddress = CredentialsHost.IpAddress, UserAgent = LongUserAgent(markerFirst) };

        await host.RunAsync((IAuthSessionService<TestUser> sessions)
            => sessions.CreateSessionAsync(user, null, client, TestContext.Current.CancellationToken));

        UserSession session = await SingleSessionAsync(host);

        Assert.Equal(client.UserAgent[..512], session.UserAgent);
        Assert.Equal(markerFirst, session.Browser?.Contains("Firefox"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RefreshSessionAsync_WhenTheUserAgentIsLong_StoresAndParsesOnlyItsFirst512Characters(bool markerFirst)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        AuthSessionResult<TestUser> signedIn = (await host.LoginAsync()).Session!;
        HttpContext httpContext = host.CreateHttpContext();
        string userAgent = LongUserAgent(markerFirst);

        httpContext.Request.Headers.UserAgent = userAgent;

        await RefreshAsync(host, signedIn.RefreshToken, httpContext);

        UserSession session = await SingleSessionAsync(host);

        Assert.Equal(userAgent[..512], session.UserAgent);
        Assert.Equal(markerFirst, session.Browser?.Contains("Firefox"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RefreshSessionAsync_WhenTheCallerHoldsATransaction_ThrowsBeforeAnyStatement(bool ambient)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        AuthSessionResult<TestUser> signedIn = (await host.LoginAsync()).Session!;
        HttpContext httpContext = host.CreateHttpContext();

        await host.AssertRefusedInTransactionAsync(ambient, nameof(IAuthSessionService<TestUser>.RefreshSessionAsync), (IAuthSessionService<TestUser> sessions)
            => sessions.RefreshSessionAsync(signedIn.RefreshToken, httpContext, TestContext.Current.CancellationToken));

        await RefreshAsync(host, signedIn.RefreshToken);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RevokeSessionAsync_WhenTheCallerHoldsATransaction_ThrowsBeforeAnyStatement(bool ambient)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        AuthSessionResult<TestUser> signedIn = (await host.LoginAsync()).Session!;

        await host.AssertRefusedInTransactionAsync(ambient, nameof(IAuthSessionService<TestUser>.RevokeSessionAsync), (IAuthSessionService<TestUser> sessions)
            => sessions.RevokeSessionAsync(signedIn.RefreshToken, TestContext.Current.CancellationToken));

        Assert.False((await SingleSessionAsync(host)).IsRevoked);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreateSessionAsync_WhenTheCallerHoldsATransaction_ThrowsBeforeAnyStatement(bool ambient)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        ClientContext clientContext = host.CreateHttpContext().GetClientContext();

        await host.AssertRefusedInTransactionAsync(ambient, nameof(IAuthSessionService<TestUser>.CreateSessionAsync), (IAuthSessionService<TestUser> sessions)
            => sessions.CreateSessionAsync(user, TestConfiguration.DefaultApp, clientContext, TestContext.Current.CancellationToken));

        Assert.Equal(0, await host.QueryAsync(database => database.UserSessions.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RefreshSessionAsync_WhenItSucceeds_ReturnsAUserWhoseChangesSaveWithTheScope(bool pooled)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(pooled: pooled);
        await host.AddUserAsync();
        AuthSessionResult<TestUser> signedIn = (await host.LoginAsync()).Session!;
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthSessionService<TestUser> sessions = scope.ServiceProvider.GetRequiredService<IAuthSessionService<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();

        AuthSessionResult<TestUser> refreshed = await sessions.RefreshSessionAsync(signedIn.RefreshToken, host.CreateHttpContext(), TestContext.Current.CancellationToken);

        Assert.Equal(EntityState.Unchanged, database.Entry(refreshed.User).State);
        Assert.Empty(database.ChangeTracker.Entries<UserSession>());

        refreshed.User.Role = "Admin";
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        Assert.Equal("Admin", await host.QueryAsync(other => other.Users.Select(user => user.Role).SingleAsync(TestContext.Current.CancellationToken)));
    }

    // F1: attaching the whole graph met the tenant the scope tracks and threw after the rotation had committed, so the client never
    // got the new token.
    [Theory]
    [InlineData("nothing")]
    [InlineData("tenant")]
    [InlineData("other-user")]
    public async Task RefreshSessionAsync_WhenTheScopeTracksTheTenantTheUserIncludes_ReturnsTheNewTokenAndATrackedUserWhoseChangesSave(
        string through
    )
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        await host.AddTenantAsync(user);
        AuthSessionResult<TestUser> signedIn = (await host.LoginAsync()).Session!;
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthSessionService<TestUser> sessions = scope.ServiceProvider.GetRequiredService<IAuthSessionService<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        await CredentialsHost.TrackTenantAsync(database, through);

        AuthSessionResult<TestUser> refreshed = await sessions.RefreshSessionAsync(signedIn.RefreshToken, host.CreateHttpContext(), TestContext.Current.CancellationToken);

        Assert.Equal(TokenHasher.Hash(refreshed.RefreshToken), (await SingleSessionAsync(host)).RefreshTokenHash);
        Assert.Equal(EntityState.Unchanged, database.Entry(refreshed.User).State);
        Assert.Equal(EntityState.Unchanged, database.Entry(refreshed.User.Tenant!).State);

        refreshed.User.Role = "Admin";
        refreshed.User.Tenant!.Name = "Difference Engines";
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        Assert.Equal("Admin", await host.QueryAsync(other => other.Users
            .Where(candidate => candidate.Id == user.Id)
            .Select(candidate => candidate.Role)
            .SingleAsync(TestContext.Current.CancellationToken)));
        Assert.Equal("Difference Engines", (await host.QueryAsync(other => other.Tenants.SingleAsync(TestContext.Current.CancellationToken))).Name);
    }

    [Fact]
    public async Task RefreshSessionAsync_WhenTheScopeTracksTheUser_ReturnsThatInstanceWithTheStoredValuesAndItsChangesSave()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        AuthSessionResult<TestUser> signedIn = (await host.LoginAsync()).Session!;
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthSessionService<TestUser> sessions = scope.ServiceProvider.GetRequiredService<IAuthSessionService<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        TestUser tracked = await database.Users.SingleAsync(TestContext.Current.CancellationToken);

        await host.ExecuteAsync(other => other.Users.ExecuteUpdateAsync(
            setters => setters.SetProperty(candidate => candidate.Role, "Admin"),
            TestContext.Current.CancellationToken
        ));

        AuthSessionResult<TestUser> refreshed = await sessions.RefreshSessionAsync(signedIn.RefreshToken, host.CreateHttpContext(), TestContext.Current.CancellationToken);

        Assert.Same(tracked, refreshed.User);
        Assert.Equal(EntityState.Unchanged, database.Entry(tracked).State);
        Assert.Equal("Admin", tracked.Role);

        tracked.Email = "changed@example.com";
        await database.SaveChangesAsync(TestContext.Current.CancellationToken);

        TestUser stored = await host.QueryAsync(other => other.Users.AsNoTracking().SingleAsync(TestContext.Current.CancellationToken));

        Assert.Equal("changed@example.com", stored.Email);
        Assert.Equal("Admin", stored.Role);
    }

    // A refresh proves the holder signed in before, so the sign-in lockout does not refuse it; a disabled account still fails.
    [Fact]
    public async Task RefreshSessionAsync_WhenTheAccountIsLocked_RotatesIt()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(3));
        TestUser user = await host.AddUserAsync();
        AuthSessionResult<TestUser> signedIn = (await host.LoginAsync()).Session!;

        await host.SetLockoutAsync(user.Id, 3, DateTimeOffset.UtcNow.AddMinutes(15));

        AuthSessionResult<TestUser> refreshed = await RefreshAsync(host, signedIn.RefreshToken);

        Assert.Equal(TokenHasher.Hash(refreshed.RefreshToken), (await SingleSessionAsync(host)).RefreshTokenHash);
        Assert.Equal(3, (await host.GetLockoutAsync(user.Id))?.AccessFailedCount);
        await Assert.ThrowsAsync<AccountLockedException>(() => host.LoginAsync());
    }

    // F4: the key alone revokes every session of the user, so the database keeps only its hash, as it does for the tokens.
    [Fact]
    public async Task CreateSessionAsync_WhenCalled_IssuesTheSessionKeyAndASecretAsTheTokenAndStoresOnlyTheKeysHash()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();

        AuthSessionResult<TestUser> signedIn = (await host.LoginAsync()).Session!;

        UserSession session = await SingleSessionAsync(host);

        Assert.Matches(_tokenShape, signedIn.RefreshToken);
        Assert.Equal(TokenHasher.Hash(KeyOf(signedIn.RefreshToken)), session.TokenKey);
        Assert.Equal(64, session.TokenKey!.Length);
        Assert.DoesNotContain(KeyOf(signedIn.RefreshToken), session.TokenKey);
    }

    [Fact]
    public async Task RefreshSessionAsync_WhenRotatedTwice_KeepsTheSessionKey()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        AuthSessionResult<TestUser> signedIn = (await host.LoginAsync()).Session!;

        AuthSessionResult<TestUser> first = await RefreshAsync(host, signedIn.RefreshToken);
        AuthSessionResult<TestUser> second = await RefreshAsync(host, first.RefreshToken);

        Assert.Matches(_tokenShape, second.RefreshToken);
        Assert.Equal(KeyOf(signedIn.RefreshToken), KeyOf(first.RefreshToken));
        Assert.Equal(KeyOf(signedIn.RefreshToken), KeyOf(second.RefreshToken));
        Assert.Equal(TokenHasher.Hash(KeyOf(signedIn.RefreshToken)), (await SingleSessionAsync(host)).TokenKey);
    }

    [Fact]
    public async Task RefreshSessionAsync_WhenTheSessionPredatesKeys_RotatesItAndGivesItAKey()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        await host.LoginAsync();
        string legacyToken = await MakeLegacySessionAsync(host);

        AuthSessionResult<TestUser> refreshed = await RefreshAsync(host, legacyToken);

        UserSession session = await SingleSessionAsync(host);

        Assert.Matches(_tokenShape, refreshed.RefreshToken);
        Assert.Equal(TokenHasher.Hash(KeyOf(refreshed.RefreshToken)), session.TokenKey);
        Assert.Equal(TokenHasher.Hash(legacyToken), session.PreviousRefreshTokenHash);
        await RefreshAsync(host, refreshed.RefreshToken);
    }

    // Without a key, an old-format token two rotations back matches nothing, as before keys; only its holder's next refresh adds one.
    [Fact]
    public async Task RefreshSessionAsync_WhenAnOldFormatTokenIsTwoRotationsBack_RefusesItWithoutRevoking()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        await host.LoginAsync();
        string legacyToken = await MakeLegacySessionAsync(host);
        AuthSessionResult<TestUser> first = await RefreshAsync(host, legacyToken);
        await RefreshAsync(host, first.RefreshToken);

        await Assert.ThrowsAsync<InvalidSessionException>(() => RefreshAsync(host, legacyToken));

        Assert.False((await SingleSessionAsync(host)).IsRevoked);
    }

    [Fact]
    public async Task RefreshSessionAsync_WhenAnOlderTokenOfTheSessionIsPresented_RevokesEverySessionOfTheUserAndForgetsTheKey()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        await host.AddUserAsync("grace");
        AuthSessionResult<TestUser> signedIn = (await host.LoginAsync()).Session!;
        AuthSessionResult<TestUser> second = (await host.LoginAsync()).Session!;
        AuthSessionResult<TestUser> otherUser = (await host.LoginAsync("grace")).Session!;
        AuthSessionResult<TestUser> first = await RefreshAsync(host, signedIn.RefreshToken);
        await RefreshAsync(host, first.RefreshToken);
        await AgeLastActivityAsync(host);

        await Assert.ThrowsAsync<InvalidSessionException>(() => RefreshAsync(host, signedIn.RefreshToken));

        Assert.True(await IsRevokedAsync(host, second.RefreshToken));
        Assert.False(await IsRevokedAsync(host, otherUser.RefreshToken));
        Assert.Equal(0, await host.QueryAsync(database => database.UserSessions
            .CountAsync(session => session.TokenKey == TokenHasher.Hash(KeyOf(signedIn.RefreshToken)), TestContext.Current.CancellationToken)));
    }

    // A token two rotations back has no grace, even right after the rotations: the grace runs from the last refresh, which a thief controls.
    [Fact]
    public async Task RefreshSessionAsync_WhenAnOlderTokenOfTheSessionIsPresentedRightAfterTheRotations_RevokesEverySessionOfTheUserAndForgetsTheKey()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        AuthSessionResult<TestUser> signedIn = (await host.LoginAsync()).Session!;
        AuthSessionResult<TestUser> other = (await host.LoginAsync()).Session!;
        AuthSessionResult<TestUser> first = await RefreshAsync(host, signedIn.RefreshToken);
        AuthSessionResult<TestUser> second = await RefreshAsync(host, first.RefreshToken);

        await Assert.ThrowsAsync<InvalidSessionException>(() => RefreshAsync(host, signedIn.RefreshToken));

        UserSession session = await host.QueryAsync(database => database.UserSessions
            .SingleAsync(candidate => candidate.RefreshTokenHash == TokenHasher.Hash(second.RefreshToken), TestContext.Current.CancellationToken));

        Assert.True(session.IsRevoked);
        Assert.True(await IsRevokedAsync(host, other.RefreshToken));
        Assert.Null(session.TokenKey);
        Assert.Null(session.PreviousRefreshTokenHash);
    }

    // A thief who refreshes a stolen token every few seconds keeps the last refresh recent; the owner's older token still revokes.
    [Fact]
    public async Task RefreshSessionAsync_WhenTheOwnerPresentsAnOlderTokenAfterAThiefRotatedTwice_RevokesEverySessionAndRefusesTheThief()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        AuthSessionResult<TestUser> owner = (await host.LoginAsync()).Session!;
        AuthSessionResult<TestUser> ownerElsewhere = (await host.LoginAsync()).Session!;
        AuthSessionResult<TestUser> thiefFirst = await RefreshAsync(host, owner.RefreshToken);
        AuthSessionResult<TestUser> thief = await RefreshAsync(host, thiefFirst.RefreshToken);

        await Assert.ThrowsAsync<InvalidSessionException>(() => RefreshAsync(host, owner.RefreshToken));

        Assert.True(await IsRevokedAsync(host, thief.RefreshToken));
        Assert.True(await IsRevokedAsync(host, ownerElsewhere.RefreshToken));
        await Assert.ThrowsAsync<InvalidSessionException>(() => RefreshAsync(host, thief.RefreshToken));
    }

    // Fix: a stolen older token must revoke once, not log its owner out again after every new sign-in.
    [Fact]
    public async Task RefreshSessionAsync_WhenAnOlderTokenIsPresentedAgainAfterANewSignIn_RevokesNothing()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        AuthSessionResult<TestUser> signedIn = (await host.LoginAsync()).Session!;
        AuthSessionResult<TestUser> first = await RefreshAsync(host, signedIn.RefreshToken);
        await RefreshAsync(host, first.RefreshToken);
        await AgeLastActivityAsync(host);
        await Assert.ThrowsAsync<InvalidSessionException>(() => RefreshAsync(host, signedIn.RefreshToken));
        AuthSessionResult<TestUser> again = (await host.LoginAsync()).Session!;

        await Assert.ThrowsAsync<InvalidSessionException>(() => RefreshAsync(host, signedIn.RefreshToken));
        await Assert.ThrowsAsync<InvalidSessionException>(() => RefreshAsync(host, first.RefreshToken));

        Assert.False(await IsRevokedAsync(host, again.RefreshToken));
        await RefreshAsync(host, again.RefreshToken);
    }

    // The previous token also carries the session's key, so its detection must forget both, or the key would revoke again.
    [Fact]
    public async Task RefreshSessionAsync_WhenThePreviousTokenIsReusedAgainAfterANewSignIn_RevokesNothing()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        AuthSessionResult<TestUser> signedIn = (await host.LoginAsync()).Session!;
        await RefreshAsync(host, signedIn.RefreshToken);
        await AgeLastActivityAsync(host);
        await Assert.ThrowsAsync<InvalidSessionException>(() => RefreshAsync(host, signedIn.RefreshToken));
        AuthSessionResult<TestUser> again = (await host.LoginAsync()).Session!;

        await Assert.ThrowsAsync<InvalidSessionException>(() => RefreshAsync(host, signedIn.RefreshToken));

        Assert.False(await IsRevokedAsync(host, again.RefreshToken));
        Assert.Equal(1, await host.QueryAsync(database => database.UserSessions.CountAsync(
            session => session.TokenKey == null && session.PreviousRefreshTokenHash == null && session.IsRevoked,
            TestContext.Current.CancellationToken
        )));
    }

    // Only the holder of one of the session's tokens knows its key, so a known key with any other secret counts as an older token.
    [Fact]
    public async Task RefreshSessionAsync_WhenATokenHasAKnownKeyAndAnotherSecret_RevokesEverySessionOfTheUser()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        AuthSessionResult<TestUser> signedIn = (await host.LoginAsync()).Session!;
        AuthSessionResult<TestUser> second = (await host.LoginAsync()).Session!;
        await AgeLastActivityAsync(host);

        await Assert.ThrowsAsync<InvalidSessionException>(() => RefreshAsync(host, $"{KeyOf(signedIn.RefreshToken)}.another-secret"));

        Assert.True(await IsRevokedAsync(host, signedIn.RefreshToken));
        Assert.True(await IsRevokedAsync(host, second.RefreshToken));
    }

    [Theory]
    [InlineData("garbage")]
    [InlineData("short.secret")]
    [InlineData(".secret")]
    [InlineData("!!!!!!!!!!!!!!!!!!!!!!.secret")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAA.secret")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAA.secret")]
    public async Task RefreshSessionAsync_WhenTheTokenIsMalformedOrHasAnUnknownKey_RevokesNothing(string refreshToken)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        AuthSessionResult<TestUser> signedIn = (await host.LoginAsync()).Session!;

        await Assert.ThrowsAsync<InvalidSessionException>(() => RefreshAsync(host, refreshToken));

        Assert.False(await IsRevokedAsync(host, signedIn.RefreshToken));
    }

    [Fact]
    public async Task RefreshSessionAsync_WhenTheCurrentTokenOfARevokedSessionIsPresented_RevokesNoOtherSession()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await host.AddUserAsync();
        AuthSessionResult<TestUser> signedOut = (await host.LoginAsync()).Session!;
        AuthSessionResult<TestUser> other = (await host.LoginAsync()).Session!;

        await RevokeAsync(host, signedOut.RefreshToken);

        await Assert.ThrowsAsync<InvalidSessionException>(() => RefreshAsync(host, signedOut.RefreshToken));

        Assert.False(await IsRevokedAsync(host, other.RefreshToken));
    }

    private static string KeyOf(string refreshToken) => refreshToken[..refreshToken.IndexOf('.')];

    private static Task<bool> IsRevokedAsync(CredentialsHost host, string refreshToken) => host.QueryAsync(database => database.UserSessions
        .Where(session => session.RefreshTokenHash == TokenHasher.Hash(refreshToken))
        .Select(session => session.IsRevoked)
        .SingleAsync(TestContext.Current.CancellationToken));

    // Turns the only session into one from before keys: no key, and a token of the old format.
    private static async Task<string> MakeLegacySessionAsync(CredentialsHost host)
    {
        string legacyToken = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(64));
        string legacyHash = TokenHasher.Hash(legacyToken);

        await host.ExecuteAsync(database => database.UserSessions.ExecuteUpdateAsync(
            setters => setters
                .SetProperty(session => session.TokenKey, (string?)null)
                .SetProperty(session => session.RefreshTokenHash, legacyHash),
            TestContext.Current.CancellationToken
        ));

        return legacyToken;
    }

    private static bool IsRotation(string sql) => sql.StartsWith("UPDATE \"user_sessions\"") && sql.Contains("\"RefreshTokenHash\" = @");

    // A 20 KB header that names Firefox at its start or only at its end.
    private static string LongUserAgent(bool markerFirst)
    {
        const string marker = "Mozilla/5.0 (X11; Linux x86_64; rv:120.0) Gecko/20100101 Firefox/120.0 ";
        string padding = new('a', 20_000 - marker.Length);

        return markerFirst ? marker + padding : padding + marker;
    }

    private static Task<UserSession> SingleSessionAsync(CredentialsHost host)
        => host.QueryAsync(database => database.UserSessions.SingleAsync(TestContext.Current.CancellationToken));

    // Moves the last rotation out of the 30-second grace, so presenting the previous or an older token counts as replay.
    private static Task AgeLastActivityAsync(CredentialsHost host)
    {
        DateTimeOffset longAgo = DateTimeOffset.UtcNow.AddMinutes(-1);

        return host.ExecuteAsync(database => database.UserSessions.ExecuteUpdateAsync(
            setters => setters.SetProperty(session => session.LastActiveAt, longAgo),
            TestContext.Current.CancellationToken
        ));
    }

    private static Task<AuthSessionResult<TestUser>> RefreshAsync(CredentialsHost host, string refreshToken, HttpContext? httpContext = null)
    {
        HttpContext context = httpContext ?? host.CreateHttpContext();

        return host.RunAsync((IAuthSessionService<TestUser> sessions)
            => sessions.RefreshSessionAsync(refreshToken, context, TestContext.Current.CancellationToken));
    }

    private static Task RevokeAsync(CredentialsHost host, string refreshToken)
        => host.RunAsync((IAuthSessionService<TestUser> sessions) => sessions.RevokeSessionAsync(refreshToken, TestContext.Current.CancellationToken));
}
