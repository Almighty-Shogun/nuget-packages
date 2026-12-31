using Microsoft.EntityFrameworkCore;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class AuthTransactionRunnerTests
{
    public static TheoryData<string> Flows =>
    [
        "login",
        "login-challenge",
        "two-factor-completion",
        "register",
        "refresh",
        "change-password",
        "forgot-password",
        "email-verification",
        "email-change",
        "enrolment"
    ];

    // The flow and the statement after which its commit fails once with an error the strategy retries.
    public static TheoryData<string, string> ReplayedCommits => new()
    {
        { "login", "INSERT INTO \"user_sessions\"" },
        { "login-challenge", "INSERT INTO \"two_factor_challenges\"" },
        { "two-factor-completion", "INSERT INTO \"user_sessions\"" },
        { "register", "INSERT INTO \"user_sessions\"" },
        { "refresh", "UPDATE \"user_sessions\" AS \"u\" SET \"Os\"" },
        { "change-password", "UPDATE \"users\" AS \"u\" SET \"Password\"" },
        { "forgot-password", "INSERT INTO \"password_reset_tokens\"" },
        { "forgot-password", "UPDATE \"password_reset_tokens\" AS \"p\" SET \"UsedAt\"" },
        { "email-verification", "INSERT INTO \"email_verification_tokens\"" },
        { "email-verification", "UPDATE \"users\" AS \"u\" SET \"EmailVerifiedAt\"" },
        { "email-change", "INSERT INTO \"email_verification_tokens\"" },
        { "email-change", "UPDATE \"users\" AS \"u\" SET \"Email\" =" },
        { "enrolment", "INSERT INTO \"two_factor_recovery_codes\"" }
    };

    private const string _newPassword = "Battery-Staple-42";

    // A retrying strategy refuses a transaction that is not started inside it, so every flow must run its units through one.
    [Theory]
    [MemberData(nameof(Flows))]
    public async Task CommitAsync_WhenTheContextUsesARetryingStrategy_EveryFlowSucceeds(string flow)
    {
        await using CredentialsHost host = await StartRetryingAsync();

        await RunFlowAsync(host, flow);
    }

    [Theory]
    [MemberData(nameof(ReplayedCommits))]
    public async Task CommitAsync_WhenTheStrategyReplaysAFailedCommit_EveryFlowSucceedsWithoutDuplicates(string flow, string statement)
    {
        await using CredentialsHost host = await StartRetryingAsync();

        // EF Core breaks an UPDATE before its SET; the statements above are written on one line.
        host.Commands.On(sql => string.Join(' ', sql.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).StartsWith(statement), _ =>
        {
            host.Commits.FailNext(TestDbException.Transient);

            return Task.CompletedTask;
        }, 1);

        await RunFlowAsync(host, flow);

        Assert.Equal(1, host.Commits.Failed);
    }

    private static Task<CredentialsHost> StartRetryingAsync() => CredentialsHost.StartAsync(
        TestConfiguration.Lockout(5),
        configureSqlite: sqlite => sqlite.ExecutionStrategy(dependencies => new RetryingStrategy(dependencies))
    );

    // Runs one flow end to end and checks it left exactly the rows it should.
    private static async Task RunFlowAsync(CredentialsHost host, string flow)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        switch (flow)
        {
            case "login":
            {
                await host.AddUserAsync();

                Assert.NotNull((await host.LoginAsync()).Session);
                Assert.Equal(1, await host.QueryAsync(database => database.UserSessions.CountAsync(cancellationToken)));

                break;
            }
            case "login-challenge":
            {
                TestUser user = await host.AddUserAsync();

                await host.EnrolAsync(user);

                Assert.True((await host.LoginAsync()).RequiresTwoFactor);
                Assert.Equal(1, await host.QueryAsync(database => database.TwoFactorChallenges.CountAsync(cancellationToken)));

                break;
            }
            case "two-factor-completion":
            {
                TestUser user = await host.AddUserAsync();
                TestEnrolment enrolment = await host.EnrolAsync(user);
                AuthLoginResult<TestUser> login = await host.LoginAsync();

                await host.CompleteTwoFactorLoginAsync(login.Challenge!, enrolment.RecoveryCodes[0]);

                Assert.Equal(1, await host.QueryAsync(database => database.UserSessions.CountAsync(cancellationToken)));
                Assert.NotNull((await host.QueryAsync(database => database.TwoFactorChallenges.SingleAsync(cancellationToken))).UsedAt);

                break;
            }
            case "register":
            {
                TestUser user = new() { Username = "ada", Email = "ada@example.com" };
                var httpContext = host.CreateHttpContext();

                await host.RunAsync((IAuthUserService<TestUser> users) => users.RegisterAsync(user, CredentialsHost.Password, httpContext, cancellationToken));

                Assert.Equal(1, await host.QueryAsync(database => database.Users.CountAsync(cancellationToken)));
                Assert.Equal(1, await host.QueryAsync(database => database.UserSessions.CountAsync(cancellationToken)));

                break;
            }
            case "refresh":
            {
                await host.AddUserAsync();

                AuthSessionResult<TestUser> session = (await host.LoginAsync()).Session!;
                var httpContext = host.CreateHttpContext();

                AuthSessionResult<TestUser> refreshed = await host.RunAsync((IAuthSessionService<TestUser> sessions)
                    => sessions.RefreshSessionAsync(session.RefreshToken, httpContext, cancellationToken));

                UserSession stored = await host.QueryAsync(database => database.UserSessions.SingleAsync(cancellationToken));

                Assert.Equal(TokenHasher.Hash(refreshed.RefreshToken), stored.RefreshTokenHash);

                break;
            }
            case "change-password":
            {
                TestUser user = await host.AddUserAsync();
                ChangePasswordRequest request = new() { CurrentPassword = CredentialsHost.Password, NewPassword = _newPassword, ConfirmPassword = _newPassword };

                await host.RunAsync((IAuthPasswordService passwords) => passwords.ChangePasswordAsync(user.Identifier, request, null, cancellationToken));

                await host.LoginAsync(password: _newPassword);

                break;
            }
            case "forgot-password":
            {
                TestUser user = await host.AddUserAsync();

                string? token = await host.RunAsync((IAuthPasswordService passwords)
                    => passwords.RequestForgotPasswordAsync(new ForgotPasswordRequest { Email = user.Email }, null, cancellationToken));

                Assert.NotNull(token);
                Assert.Equal(1, await host.QueryAsync(database => database.PasswordResetTokens.CountAsync(cancellationToken)));

                await host.RunAsync((IAuthPasswordService passwords) => passwords.CompleteForgotPasswordAsync(
                    new CompleteForgotPasswordRequest { Token = token, NewPassword = _newPassword, ConfirmPassword = _newPassword },
                    cancellationToken
                ));
                await host.LoginAsync(password: _newPassword);

                break;
            }
            case "email-verification":
            {
                TestUser user = await host.AddUserAsync();

                string token = await host.RunAsync((IAuthEmailService emails) => emails.RequestVerificationAsync(user.Identifier, cancellationToken));

                Assert.Equal(1, await host.QueryAsync(database => database.EmailVerificationTokens.CountAsync(cancellationToken)));

                await host.RunAsync((IAuthEmailService emails)
                    => emails.CompleteVerificationAsync(new CompleteEmailVerificationRequest { Token = token }, cancellationToken));

                Assert.NotNull((await host.QueryAsync(database => database.Users.SingleAsync(cancellationToken))).EmailVerifiedAt);

                break;
            }
            case "email-change":
            {
                TestUser user = await host.AddUserAsync();

                string token = await host.RunAsync((IAuthEmailService emails)
                    => emails.RequestEmailChangeAsync(user.Identifier, "new@example.com", cancellationToken));

                Assert.Equal(1, await host.QueryAsync(database => database.EmailVerificationTokens.CountAsync(cancellationToken)));

                await host.RunAsync((IAuthEmailService emails)
                    => emails.CompleteEmailChangeAsync(new CompleteEmailVerificationRequest { Token = token }, null, cancellationToken));

                Assert.Equal("new@example.com", (await host.QueryAsync(database => database.Users.SingleAsync(cancellationToken))).Email);

                break;
            }
            case "enrolment":
            {
                TestUser user = await host.AddUserAsync();
                TestEnrolment enrolment = await host.EnrolAsync(user);

                List<string> stored = await host.QueryAsync(database => database.TwoFactorRecoveryCodes
                    .Select(code => code.CodeHash)
                    .ToListAsync(cancellationToken));

                Assert.Equal(enrolment.RecoveryCodes.Select(TokenHasher.Hash).Order(), stored.Order());

                break;
            }
            default:
                throw new ArgumentOutOfRangeException(nameof(flow), flow, "Unknown flow.");
        }
    }
}
