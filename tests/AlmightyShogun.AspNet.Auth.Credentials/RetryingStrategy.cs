using Microsoft.EntityFrameworkCore.Storage;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

// A retrying execution strategy, as EnableRetryOnFailure registers one, that retries the injected transient failure.
public sealed class RetryingStrategy(ExecutionStrategyDependencies dependencies) : ExecutionStrategy(dependencies, 3, TimeSpan.FromMilliseconds(10))
{
    protected override bool ShouldRetryOn(Exception exception) => exception is TestDbException { SqlState: TestDbException.TransientState };
}
