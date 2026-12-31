using Microsoft.EntityFrameworkCore;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class ConflictRetryTests
{
    [Fact]
    public async Task RunAsync_WhenEveryAttemptConflicts_ThrowsConcurrentSessionUpdateWithTheLastFailureAfterThreeAttempts()
    {
        int attempts = 0;
        TestDbException last = TestDbException.Conflict();

        ConcurrentSessionUpdateException exception = await Assert.ThrowsAsync<ConcurrentSessionUpdateException>(() => ConflictRetry.RunAsync(() =>
        {
            attempts++;

            return Task.FromException<bool>(attempts is 3 ? last : TestDbException.Conflict());
        }));

        Assert.Equal(3, attempts);
        Assert.Same(last, exception.InnerException);
    }

    [Fact]
    public async Task RunAsync_WhenEveryAttemptReportsNoCommit_ThrowsConcurrentSessionUpdateWithoutAnInnerException()
    {
        int attempts = 0;

        ConcurrentSessionUpdateException exception = await Assert.ThrowsAsync<ConcurrentSessionUpdateException>(() => ConflictRetry.RunAsync(() =>
        {
            attempts++;

            return Task.FromResult(false);
        }));

        Assert.Equal(3, attempts);
        Assert.Null(exception.InnerException);
    }

    [Theory]
    [InlineData("40001")]
    [InlineData("40P01")]
    public async Task RunAsync_WhenAnAttemptConflicts_RunsItAgain(string sqlState)
    {
        int attempts = 0;

        await ConflictRetry.RunAsync(() =>
        {
            attempts++;

            return attempts is 1 ? Task.FromException<bool>(new TestDbException(sqlState)) : Task.FromResult(true);
        });

        Assert.Equal(2, attempts);
    }

    [Fact]
    public async Task RunAsync_WhenTheFailureIsAConcurrencyException_RunsItAgain()
    {
        int attempts = 0;

        await ConflictRetry.RunAsync(() =>
        {
            attempts++;

            return attempts is 1 ? Task.FromException<bool>(new DbUpdateConcurrencyException()) : Task.FromResult(true);
        });

        Assert.Equal(2, attempts);
    }

    [Fact]
    public async Task RunAsync_WhenTheFailureIsNoConflict_ThrowsItAtOnce()
    {
        int attempts = 0;

        await Assert.ThrowsAsync<TestDbException>(() => ConflictRetry.RunAsync(() =>
        {
            attempts++;

            return Task.FromException<bool>(TestDbException.Failure());
        }));

        Assert.Equal(1, attempts);
    }
}
