using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class AuthDbContextFactoryTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Create_WhenTheContextIsRegisteredPlainOrPooled_ReturnsANewInstanceOfTheConsumersType(bool pooled)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync(pooled: pooled);
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthDbContextFactory<TestUser> factory = scope.ServiceProvider.GetRequiredService<IAuthDbContextFactory<TestUser>>();
        TestDbContext scoped = scope.ServiceProvider.GetRequiredService<TestDbContext>();

        await using AuthDbContext<TestUser> first = factory.Create();
        await using AuthDbContext<TestUser> second = factory.Create();

        Assert.IsType<TestDbContext>(first);
        Assert.NotSame(scoped, first);
        Assert.NotSame(first, second);
        Assert.Equal(0, await first.Users.CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Create_WhenTheScopesContextHasPendingChanges_ReturnsAContextWithoutThem()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        IAuthDbContextFactory<TestUser> factory = scope.ServiceProvider.GetRequiredService<IAuthDbContextFactory<TestUser>>();
        TestDbContext scoped = scope.ServiceProvider.GetRequiredService<TestDbContext>();

        scoped.Users.Add(new TestUser { Username = "grace", Email = "grace@example.com" });

        await using AuthDbContext<TestUser> created = factory.Create();

        Assert.Empty(created.ChangeTracker.Entries());
        Assert.Equal(0, await created.SaveChangesAsync(TestContext.Current.CancellationToken));
    }
}
