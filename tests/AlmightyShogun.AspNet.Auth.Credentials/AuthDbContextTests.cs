using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class AuthDbContextTests
{
    [Theory]
    [InlineData(typeof(TestUser), nameof(AuthUser.Username))]
    [InlineData(typeof(TestUser), nameof(AuthUser.Email))]
    [InlineData(typeof(TestUser), nameof(AuthUser.Identifier))]
    [InlineData(typeof(UserSession), nameof(UserSession.RefreshTokenHash))]
    [InlineData(typeof(PasswordResetToken), nameof(PasswordResetToken.TokenHash))]
    [InlineData(typeof(PasswordResetToken), nameof(PasswordResetToken.UserId))]
    [InlineData(typeof(EmailVerificationToken), nameof(EmailVerificationToken.TokenHash))]
    [InlineData(typeof(TwoFactorChallenge), nameof(TwoFactorChallenge.TokenHash))]
    [InlineData(typeof(UserTwoFactor), nameof(UserTwoFactor.UserId))]
    [InlineData(typeof(UserLockout), nameof(UserLockout.UserId))]
    public async Task OnModelCreating_WhenTheModelIsBuilt_IndexesTheColumnUniquely(Type entityType, string property)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();

        IIndex? index = Model(host).FindEntityType(entityType)!.GetIndexes()
            .SingleOrDefault(candidate => candidate.Properties.Select(column => column.Name).SequenceEqual([property]));

        Assert.True(index?.IsUnique, $"{entityType.Name}.{property} has no unique index.");
    }

    [Fact]
    public async Task OnModelCreating_WhenTheModelIsBuilt_IndexesRecoveryCodesWithoutUniqueness()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();

        IIndex index = Model(host).FindEntityType(typeof(TwoFactorRecoveryCode))!.GetIndexes().Single();

        Assert.Equal([nameof(TwoFactorRecoveryCode.UserTwoFactorId), nameof(TwoFactorRecoveryCode.CodeHash)], index.Properties.Select(column => column.Name));
        Assert.False(index.IsUnique);
    }

    // Reuse detection looks a presented token up by this column on every refresh of an unknown token.
    [Fact]
    public async Task OnModelCreating_WhenTheModelIsBuilt_IndexesThePreviousRefreshTokenHash()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();

        IIndex? index = Model(host).FindEntityType(typeof(UserSession))!.GetIndexes()
            .SingleOrDefault(candidate => candidate.Properties.Select(column => column.Name).SequenceEqual([nameof(UserSession.PreviousRefreshTokenHash)]));

        Assert.NotNull(index);
        Assert.False(index.IsUnique);
    }

    [Fact]
    public async Task OnModelCreating_WhenAUserIsDeleted_CascadesToEveryCredentialRow()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(TestConfiguration.Lockout(5));
        TestUser user = await host.AddUserAsync();

        await host.LoginAsync();
        await host.EnrolAsync(user);
        await host.LoginAsync();
        await host.SetLockoutAsync(user.Id, 1);
        await host.RunAsync((IAuthEmailService emails) => emails.RequestVerificationAsync(user.Identifier, TestContext.Current.CancellationToken));
        await host.RunAsync((IAuthPasswordService passwords) => passwords.RequestForgotPasswordAsync(
            new ForgotPasswordRequest { Email = user.Email },
            null,
            TestContext.Current.CancellationToken
        ));

        await host.ExecuteAsync(async database =>
        {
            database.Users.Remove(await database.Users.SingleAsync(TestContext.Current.CancellationToken));

            await database.SaveChangesAsync(TestContext.Current.CancellationToken);
        });

        Assert.Equal(0, await host.QueryAsync(async database =>
            await database.UserSessions.CountAsync(TestContext.Current.CancellationToken)
            + await database.UserLockouts.CountAsync(TestContext.Current.CancellationToken)
            + await database.UserTwoFactors.CountAsync(TestContext.Current.CancellationToken)
            + await database.TwoFactorRecoveryCodes.CountAsync(TestContext.Current.CancellationToken)
            + await database.TwoFactorChallenges.CountAsync(TestContext.Current.CancellationToken)
            + await database.PasswordResetTokens.CountAsync(TestContext.Current.CancellationToken)
            + await database.EmailVerificationTokens.CountAsync(TestContext.Current.CancellationToken)));
    }

    [Theory]
    [InlineData(typeof(TestUser), "users")]
    [InlineData(typeof(UserSession), "user_sessions")]
    [InlineData(typeof(UserLockout), "user_lockouts")]
    [InlineData(typeof(UserTwoFactor), "user_two_factors")]
    [InlineData(typeof(TwoFactorChallenge), "two_factor_challenges")]
    [InlineData(typeof(TwoFactorRecoveryCode), "two_factor_recovery_codes")]
    [InlineData(typeof(PasswordResetToken), "password_reset_tokens")]
    [InlineData(typeof(EmailVerificationToken), "email_verification_tokens")]
    public async Task OnModelCreating_WhenTheModelIsBuilt_NamesEachTableInSnakeCase(Type entityType, string table)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();

        Assert.Equal(table, Model(host).FindEntityType(entityType)!.GetTableName());
    }

    private static IModel Model(CredentialsHost host)
    {
        using IServiceScope scope = host.Services.CreateScope();

        return scope.ServiceProvider.GetRequiredService<TestDbContext>().Model;
    }
}
