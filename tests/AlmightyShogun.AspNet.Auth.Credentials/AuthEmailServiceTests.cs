using Microsoft.EntityFrameworkCore;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class AuthEmailServiceTests
{
    [Fact]
    public async Task CompleteVerificationAsync_WhenTheTokenIsActive_MarksTheEmailVerifiedOnce()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        string token = await RequestVerificationAsync(host, user);

        await CompleteVerificationAsync(host, token);

        Assert.NotNull((await StoredUserAsync(host, user)).EmailVerifiedAt);
        await Assert.ThrowsAsync<InvalidEmailVerificationTokenException>(() => CompleteVerificationAsync(host, token));
    }

    [Fact]
    public async Task RequestVerificationAsync_WhenRequestedAgain_RetiresThePreviousToken()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        string first = await RequestVerificationAsync(host, user);
        string second = await RequestVerificationAsync(host, user);

        EmailVerificationToken stored = await host.QueryAsync(database => database.EmailVerificationTokens
            .SingleAsync(token => token.TokenHash == TokenHasher.Hash(second), TestContext.Current.CancellationToken));

        Assert.Equal(EmailVerificationPurpose.Registration, stored.Purpose);
        Assert.Equal(user.Email, stored.Email);
        Assert.Equal(stored.CreatedAt.AddMinutes(1440), stored.ExpiresAt, TimeSpan.FromMilliseconds(1));
        await Assert.ThrowsAsync<InvalidEmailVerificationTokenException>(() => CompleteVerificationAsync(host, first));
        await CompleteVerificationAsync(host, second);
    }

    [Fact]
    public async Task RequestVerificationAsync_WhenTheUserIsUnknown_ThrowsInvalidCredentials()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => host.RunAsync((IAuthEmailService emails)
            => emails.RequestVerificationAsync(Guid.NewGuid(), TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task CompleteVerificationAsync_WhenTheTokenIsUnknown_ThrowsInvalidEmailVerificationToken()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();

        await Assert.ThrowsAsync<InvalidEmailVerificationTokenException>(() => CompleteVerificationAsync(host, "unknown"));
    }

    [Fact]
    public async Task CompleteVerificationAsync_WhenTheTokenHasExpired_ThrowsInvalidEmailVerificationToken()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        string token = await RequestVerificationAsync(host, user);

        await ExpireTokensAsync(host);

        await Assert.ThrowsAsync<InvalidEmailVerificationTokenException>(() => CompleteVerificationAsync(host, token));
    }

    [Fact]
    public async Task CompleteVerificationAsync_WhenTheTokenIsForAnEmailChange_ThrowsInvalidEmailVerificationToken()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        string token = await RequestEmailChangeAsync(host, user, "new@example.com");

        await Assert.ThrowsAsync<InvalidEmailVerificationTokenException>(() => CompleteVerificationAsync(host, token));
    }

    [Fact]
    public async Task CompleteVerificationAsync_WhenTheAccountNoLongerHoldsTheAddress_ThrowsInvalidEmailVerificationToken()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        string token = await RequestVerificationAsync(host, user);

        await host.ExecuteAsync(database => database.Users.ExecuteUpdateAsync(
            setters => setters.SetProperty(candidate => candidate.Email, "moved@example.com"),
            TestContext.Current.CancellationToken
        ));

        await Assert.ThrowsAsync<InvalidEmailVerificationTokenException>(() => CompleteVerificationAsync(host, token));
    }

    [Fact]
    public async Task CompleteVerificationAsync_WhenEveryCommitLosesToAConflict_ThrowsConcurrentSessionUpdateAndLeavesTheTokenUnspent()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        string token = await RequestVerificationAsync(host, user);

        FailEachCommitAfter(host, "SET \"EmailVerifiedAt\"");

        await Assert.ThrowsAsync<ConcurrentSessionUpdateException>(() => CompleteVerificationAsync(host, token));

        Assert.Null((await StoredUserAsync(host, user)).EmailVerifiedAt);

        host.Commands.Clear();

        await CompleteVerificationAsync(host, token);
    }

    [Fact]
    public async Task RequestEmailChangeAsync_WhenTheAddressIsTaken_ThrowsEmailTaken()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        await host.AddUserAsync("grace", "grace@example.com");

        await Assert.ThrowsAsync<EmailTakenException>(() => RequestEmailChangeAsync(host, user, "grace@example.com"));
    }

    [Fact]
    public async Task RequestEmailChangeAsync_WhenTheAddressIsAnotherAccountsUsername_ThrowsEmailTaken()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        await host.AddUserAsync("grace@example.com", "grace@example.org");

        await Assert.ThrowsAsync<EmailTakenException>(() => RequestEmailChangeAsync(host, user, "grace@example.com"));
    }

    [Fact]
    public async Task RequestEmailChangeAsync_WhenTheUserIsUnknown_ThrowsInvalidCredentials()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser stranger = new() { Username = "nobody", Email = "nobody@example.com" };

        await Assert.ThrowsAsync<InvalidCredentialsException>(() => RequestEmailChangeAsync(host, stranger, "new@example.com"));
    }

    [Fact]
    public async Task CompleteEmailChangeAsync_WhenTheTokenIsActive_MovesTheAddressAndRevokesWhatTheOldOneSecured()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        AuthSessionResult<TestUser> current = (await host.LoginAsync()).Session!;
        AuthSessionResult<TestUser> other = (await host.LoginAsync()).Session!;
        string registrationToken = await RequestVerificationAsync(host, user);
        string? resetToken = await host.RunAsync((IAuthPasswordService passwords) => passwords.RequestForgotPasswordAsync(
            new ForgotPasswordRequest { Email = user.Email },
            null,
            TestContext.Current.CancellationToken
        ));
        string changeToken = await RequestEmailChangeAsync(host, user, "new@example.com");

        await CompleteEmailChangeAsync(host, changeToken, current.RefreshToken);

        TestUser stored = await StoredUserAsync(host, user);

        Assert.Equal("new@example.com", stored.Email);
        Assert.NotNull(stored.EmailVerifiedAt);
        Assert.False(await IsRevokedAsync(host, current.RefreshToken));
        Assert.True(await IsRevokedAsync(host, other.RefreshToken));
        await Assert.ThrowsAsync<InvalidEmailVerificationTokenException>(() => CompleteVerificationAsync(host, registrationToken));
        await Assert.ThrowsAsync<InvalidEmailVerificationTokenException>(() => CompleteEmailChangeAsync(host, changeToken));
        await Assert.ThrowsAsync<InvalidPasswordResetTokenException>(() => host.RunAsync((IAuthPasswordService passwords)
            => passwords.CompleteForgotPasswordAsync(
                new CompleteForgotPasswordRequest { Token = resetToken!, NewPassword = "Battery-Staple-42", ConfirmPassword = "Battery-Staple-42" },
                TestContext.Current.CancellationToken
            )));
    }

    [Fact]
    public async Task CompleteEmailChangeAsync_WhenNoSessionIsKept_RevokesEverySession()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        AuthSessionResult<TestUser> session = (await host.LoginAsync()).Session!;
        string changeToken = await RequestEmailChangeAsync(host, user, "new@example.com");

        await CompleteEmailChangeAsync(host, changeToken);

        Assert.True(await IsRevokedAsync(host, session.RefreshToken));
    }

    [Fact]
    public async Task CompleteEmailChangeAsync_WhenTheTokenIsForRegistration_ThrowsInvalidEmailVerificationToken()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        string token = await RequestVerificationAsync(host, user);

        await Assert.ThrowsAsync<InvalidEmailVerificationTokenException>(() => CompleteEmailChangeAsync(host, token));
    }

    [Fact]
    public async Task CompleteEmailChangeAsync_WhenTheTokenHasExpired_ThrowsInvalidEmailVerificationToken()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        string token = await RequestEmailChangeAsync(host, user, "new@example.com");

        await ExpireTokensAsync(host);

        await Assert.ThrowsAsync<InvalidEmailVerificationTokenException>(() => CompleteEmailChangeAsync(host, token));
    }

    [Fact]
    public async Task CompleteEmailChangeAsync_WhenTheAddressWasTakenSinceTheRequest_ThrowsEmailTakenAndLeavesTheTokenUnspent()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        string token = await RequestEmailChangeAsync(host, user, "new@example.com");
        TestUser grace = await host.AddUserAsync("grace", "new@example.com");

        await Assert.ThrowsAsync<EmailTakenException>(() => CompleteEmailChangeAsync(host, token));

        await host.ExecuteAsync(database => database.Users.Where(candidate => candidate.Id == grace.Id).ExecuteDeleteAsync(TestContext.Current.CancellationToken));

        await CompleteEmailChangeAsync(host, token);
    }

    // F7: two email changes to one address both passed the availability check, and the second update's unique violation was a 500.
    [Fact]
    public async Task CompleteEmailChangeAsync_WhenAConcurrentChangeTookTheAddressAfterTheCheck_ThrowsEmailTakenAndLeavesTheTokenUnspent()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        string token = await RequestEmailChangeAsync(host, user, "new@example.com");
        TestUser grace = await host.AddUserAsync("grace", "new@example.com");

        host.PassUserExistenceChecks(1);

        await Assert.ThrowsAsync<EmailTakenException>(() => CompleteEmailChangeAsync(host, token));

        Assert.Equal(user.Email, (await StoredUserAsync(host, user)).Email);
        await host.ExecuteAsync(database => database.Users.Where(candidate => candidate.Id == grace.Id).ExecuteDeleteAsync(TestContext.Current.CancellationToken));
        await CompleteEmailChangeAsync(host, token);
    }

    // F6: every request added a row and kept the ones it retired, so the table grew with each request.
    [Fact]
    public async Task RequestVerificationAsync_WhenRequested_DeletesTheUsersUsedAndExpiredTokensAndKeepsTheActiveOnes()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        TestUser grace = await host.AddUserAsync("grace");
        await RequestVerificationAsync(host, user);
        await ExpireTokensAsync(host);
        string otherUsers = await RequestVerificationAsync(host, grace);
        string emailChange = await RequestEmailChangeAsync(host, user, "new@example.com");
        await RequestVerificationAsync(host, user);

        string latest = await RequestVerificationAsync(host, user);

        List<string> stored = await host.QueryAsync(database => database.EmailVerificationTokens
            .Select(token => token.TokenHash)
            .ToListAsync(TestContext.Current.CancellationToken));

        Assert.Equal(
            new[] { otherUsers, emailChange, latest }.Select(TokenHasher.Hash).Order(),
            stored.Order()
        );
        await CompleteEmailChangeAsync(host, emailChange);
    }

    [Fact]
    public async Task CompleteEmailChangeAsync_WhenEveryCommitLosesToAConflict_ThrowsConcurrentSessionUpdateAndChangesNothing()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        string token = await RequestEmailChangeAsync(host, user, "new@example.com");

        FailEachCommitAfter(host, "SET \"Email\" =");

        await Assert.ThrowsAsync<ConcurrentSessionUpdateException>(() => CompleteEmailChangeAsync(host, token));

        Assert.Equal(user.Email, (await StoredUserAsync(host, user)).Email);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RequestVerificationAsync_WhenTheCallerHoldsATransaction_ThrowsBeforeAnyStatement(bool ambient)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        await host.AssertRefusedInTransactionAsync(ambient, nameof(IAuthEmailService.RequestVerificationAsync), (IAuthEmailService emails)
            => emails.RequestVerificationAsync(user.Identifier, TestContext.Current.CancellationToken));

        Assert.Equal(0, await host.QueryAsync(database => database.EmailVerificationTokens.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RequestEmailChangeAsync_WhenTheCallerHoldsATransaction_ThrowsBeforeAnyStatement(bool ambient)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();

        await host.AssertRefusedInTransactionAsync(ambient, nameof(IAuthEmailService.RequestEmailChangeAsync), (IAuthEmailService emails)
            => emails.RequestEmailChangeAsync(user.Identifier, "new@example.com", TestContext.Current.CancellationToken));

        Assert.Equal(0, await host.QueryAsync(database => database.EmailVerificationTokens.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompleteVerificationAsync_WhenTheCallerHoldsATransaction_ThrowsBeforeAnyStatement(bool ambient)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        string token = await RequestVerificationAsync(host, user);
        CompleteEmailVerificationRequest request = new() { Token = token };

        await host.AssertRefusedInTransactionAsync(ambient, nameof(IAuthEmailService.CompleteVerificationAsync), (IAuthEmailService emails)
            => emails.CompleteVerificationAsync(request, TestContext.Current.CancellationToken));

        Assert.Null((await StoredUserAsync(host, user)).EmailVerifiedAt);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompleteEmailChangeAsync_WhenTheCallerHoldsATransaction_ThrowsBeforeAnyStatement(bool ambient)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        string token = await RequestEmailChangeAsync(host, user, "new@example.com");
        CompleteEmailVerificationRequest request = new() { Token = token };

        await host.AssertRefusedInTransactionAsync(ambient, nameof(IAuthEmailService.CompleteEmailChangeAsync), (IAuthEmailService emails)
            => emails.CompleteEmailChangeAsync(request, null, TestContext.Current.CancellationToken));

        Assert.Equal(user.Email, (await StoredUserAsync(host, user)).Email);
    }

    // F6: a request also deletes the user's tokens of the other purpose that can no longer be used, and keeps its active one.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RequestVerificationAsync_WhenAnEmailChangeTokenWasUsedOrExpired_DeletesIt(bool used)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        string emailChange = await RequestEmailChangeAsync(host, user, "new@example.com");

        if (used)
        {
            await CompleteEmailChangeAsync(host, emailChange);
        }
        else
        {
            await ExpireTokensAsync(host);
        }

        string latest = await RequestVerificationAsync(host, user);

        List<string> stored = await host.QueryAsync(database => database.EmailVerificationTokens
            .Select(token => token.TokenHash)
            .ToListAsync(TestContext.Current.CancellationToken));

        Assert.Equal([TokenHasher.Hash(latest)], stored);
    }

    [Fact]
    public async Task RequestEmailChangeAsync_WhenAVerificationIsPending_KeepsItsToken()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser user = await host.AddUserAsync();
        string verification = await RequestVerificationAsync(host, user);

        await RequestEmailChangeAsync(host, user, "new@example.com");

        await CompleteVerificationAsync(host, verification);

        Assert.NotNull((await StoredUserAsync(host, user)).EmailVerifiedAt);
    }

    private static void FailEachCommitAfter(CredentialsHost host, string setClause)
        => host.Commands.On(sql => sql.StartsWith("UPDATE \"users\"") && sql.Contains(setClause), _ =>
        {
            host.Commits.FailNext(TestDbException.Conflict);

            return Task.CompletedTask;
        });

    private static Task ExpireTokensAsync(CredentialsHost host)
    {
        DateTimeOffset past = DateTimeOffset.UtcNow.AddMinutes(-1);

        return host.ExecuteAsync(database => database.EmailVerificationTokens.ExecuteUpdateAsync(
            setters => setters.SetProperty(token => token.ExpiresAt, past),
            TestContext.Current.CancellationToken
        ));
    }

    private static Task<TestUser> StoredUserAsync(CredentialsHost host, TestUser user) => host.QueryAsync(database => database.Users
        .AsNoTracking()
        .SingleAsync(candidate => candidate.Id == user.Id, TestContext.Current.CancellationToken));

    private static Task<bool> IsRevokedAsync(CredentialsHost host, string refreshToken) => host.QueryAsync(database => database.UserSessions
        .Where(session => session.RefreshTokenHash == TokenHasher.Hash(refreshToken))
        .Select(session => session.IsRevoked)
        .SingleAsync(TestContext.Current.CancellationToken));

    private static Task<string> RequestVerificationAsync(CredentialsHost host, TestUser user)
        => host.RunAsync((IAuthEmailService emails) => emails.RequestVerificationAsync(user.Identifier, TestContext.Current.CancellationToken));

    private static Task<string> RequestEmailChangeAsync(CredentialsHost host, TestUser user, string newEmail)
        => host.RunAsync((IAuthEmailService emails) => emails.RequestEmailChangeAsync(user.Identifier, newEmail, TestContext.Current.CancellationToken));

    private static Task CompleteVerificationAsync(CredentialsHost host, string token)
        => host.RunAsync((IAuthEmailService emails) => emails.CompleteVerificationAsync(
            new CompleteEmailVerificationRequest { Token = token },
            TestContext.Current.CancellationToken
        ));

    private static Task CompleteEmailChangeAsync(CredentialsHost host, string token, string? currentRefreshToken = null)
        => host.RunAsync((IAuthEmailService emails) => emails.CompleteEmailChangeAsync(
            new CompleteEmailVerificationRequest { Token = token },
            currentRefreshToken,
            TestContext.Current.CancellationToken
        ));
}
