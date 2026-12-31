using System.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore.Storage;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class AuthCallerTransactionGuardTests
{
    [Fact]
    public async Task EnsureNoTransaction_WhenTheScopesContextHasAnOpenTransaction_ThrowsNamingTheMethod()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        AuthCallerTransactionGuard<TestUser> guard = scope.ServiceProvider.GetRequiredService<AuthCallerTransactionGuard<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();

        await using IDbContextTransaction transaction = await database.Database.BeginTransactionAsync(TestContext.Current.CancellationToken);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => guard.EnsureNoTransaction("LoginAsync"));

        Assert.Equal("Commit or roll back the open transaction before calling LoginAsync.", exception.Message);
    }

    [Fact]
    public async Task EnsureNoTransaction_WhenAnAmbientTransactionExists_Throws()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        AuthCallerTransactionGuard<TestUser> guard = scope.ServiceProvider.GetRequiredService<AuthCallerTransactionGuard<TestUser>>();

        using TransactionScope ambient = new(TransactionScopeAsyncFlowOption.Enabled);

        Assert.Throws<InvalidOperationException>(() => guard.EnsureNoTransaction("LoginAsync"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EnsureNoTransaction_WhenTheScopesTransactionEnded_DoesNotThrow(bool commit)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        AuthCallerTransactionGuard<TestUser> guard = scope.ServiceProvider.GetRequiredService<AuthCallerTransactionGuard<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();

        await using (IDbContextTransaction transaction = await database.Database.BeginTransactionAsync(TestContext.Current.CancellationToken))
        {
            if (commit)
            {
                await transaction.CommitAsync(TestContext.Current.CancellationToken);
            }
            else
            {
                await transaction.RollbackAsync(TestContext.Current.CancellationToken);
            }
        }

        guard.EnsureNoTransaction("LoginAsync");
    }

    [Fact]
    public async Task EnsureNoTransaction_WhenTheAmbientTransactionIsSuppressed_DoesNotThrow()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        AuthCallerTransactionGuard<TestUser> guard = scope.ServiceProvider.GetRequiredService<AuthCallerTransactionGuard<TestUser>>();

        using TransactionScope ambient = new(TransactionScopeAsyncFlowOption.Enabled);
        using TransactionScope suppressed = new(TransactionScopeOption.Suppress, TransactionScopeAsyncFlowOption.Enabled);

        guard.EnsureNoTransaction("LoginAsync");
    }
}
