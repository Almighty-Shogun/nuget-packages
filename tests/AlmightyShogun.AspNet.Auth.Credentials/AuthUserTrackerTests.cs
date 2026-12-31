using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class AuthUserTrackerTests
{
    [Fact]
    public async Task AcceptInserted_WhenTheScopeDoesNotTrackTheEntityAsAdded_LeavesItsStateAlone()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser stored = await host.AddUserAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        AuthUserTracker<TestUser> tracker = scope.ServiceProvider.GetRequiredService<AuthUserTracker<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        TestUser untracked = new() { Username = "grace", Email = "grace@example.com" };
        TestUser modified = await database.Users.SingleAsync(TestContext.Current.CancellationToken);

        modified.Role = "Admin";

        tracker.AcceptInserted(new Dictionary<object, PropertyValues>(ReferenceEqualityComparer.Instance)
        {
            [untracked] = database.Entry(modified).CurrentValues.Clone(),
            [modified] = database.Entry(modified).CurrentValues.Clone()
        });

        Assert.Equal(EntityState.Detached, database.Entry(untracked).State);
        Assert.Equal(EntityState.Modified, database.Entry(modified).State);
        Assert.Equal(stored.Id, modified.Id);
    }

    [Theory]
    [InlineData(EntityState.Unchanged, true)]
    [InlineData(EntityState.Modified, true)]
    [InlineData(EntityState.Added, false)]
    [InlineData(EntityState.Detached, false)]
    public async Task IsTrackedAsStored_WhenTheScopeTracksTheEntityInAState_AnswersWhetherItIsStored(EntityState state, bool expected)
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        AuthUserTracker<TestUser> tracker = scope.ServiceProvider.GetRequiredService<AuthUserTracker<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        TestUser user = new() { Id = 7, Username = "ada", Email = "ada@example.com" };

        database.Entry(user).State = state;

        Assert.Equal(expected, tracker.IsTrackedAsStored(user));
    }

    [Fact]
    public async Task AcceptInserted_WhenTheScopeTracksTheEntityAsAdded_TakesTheInsertedKeyAndMarksItUnchanged()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        AuthUserTracker<TestUser> tracker = scope.ServiceProvider.GetRequiredService<AuthUserTracker<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        TestUser added = new() { Username = "grace", Email = "grace@example.com" };

        database.Users.Add(added);

        PropertyValues inserted = database.Entry(added).CurrentValues.Clone();

        inserted[nameof(TestUser.Id)] = 42;

        tracker.AcceptInserted(new Dictionary<object, PropertyValues>(ReferenceEqualityComparer.Instance) { [added] = inserted });

        Assert.Equal(EntityState.Unchanged, database.Entry(added).State);
        Assert.Equal(42, added.Id);
        Assert.False(database.Entry(added).Property(user => user.Id).IsTemporary);
    }

    // The user's row can disappear between the package's commit and the tracking, as when another request deletes the account.
    [Fact]
    public async Task TrackAsync_WhenTheTrackedUsersRowIsGone_ReturnsTheTrackedInstanceAsItWas()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser stored = await host.AddUserAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        AuthUserTracker<TestUser> tracker = scope.ServiceProvider.GetRequiredService<AuthUserTracker<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        TestUser tracked = await database.Users.SingleAsync(TestContext.Current.CancellationToken);

        await host.ExecuteAsync(other => other.Users.ExecuteDeleteAsync(TestContext.Current.CancellationToken));

        TestUser result = await tracker.TrackAsync(stored, TestContext.Current.CancellationToken);

        Assert.Same(tracked, result);
        Assert.Equal(EntityState.Unchanged, database.Entry(tracked).State);
        Assert.Equal("User", tracked.Role);
    }

    // A consumer's query filter can hide the user from the tracking query; the instance the scope already tracks is returned then.
    [Fact]
    public async Task TrackAsync_WhenTheScopeTracksTheUserButItsQueryHidesIt_ReturnsTheTrackedInstanceWithTheStoredValues()
    {
        await using CredentialsHost host = await CredentialsHost.StartAsync();
        TestUser stored = await host.AddUserAsync();
        await using AsyncServiceScope scope = host.Services.CreateAsyncScope();
        AuthUserTracker<TestUser> tracker = scope.ServiceProvider.GetRequiredService<AuthUserTracker<TestUser>>();
        TestDbContext database = scope.ServiceProvider.GetRequiredService<TestDbContext>();
        TestUser tracked = await database.Users.SingleAsync(TestContext.Current.CancellationToken);

        await host.ExecuteAsync(other => other.Users.ExecuteUpdateAsync(
            setters => setters.SetProperty(user => user.Role, "Admin"),
            TestContext.Current.CancellationToken
        ));
        database.HideUsers = true;

        TestUser result = await tracker.TrackAsync(stored, TestContext.Current.CancellationToken);

        Assert.Same(tracked, result);
        Assert.Equal(EntityState.Unchanged, database.Entry(tracked).State);
        Assert.Equal("Admin", tracked.Role);
        Assert.Equal(EntityState.Detached, database.Entry(stored).State);
    }
}
