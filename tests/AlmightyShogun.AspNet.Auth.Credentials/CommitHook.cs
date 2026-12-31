using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

// Fails the next transaction commit once armed, so a test can make a commit lose to a concurrent write.
public sealed class CommitHook : DbTransactionInterceptor
{
    public int Failed => _failed;

    private int _failed;

    private Func<Exception>? _nextFailure;

    public void FailNext(Func<Exception> exception) => Interlocked.Exchange(ref _nextFailure, exception);

    public override ValueTask<InterceptionResult> TransactionCommittingAsync(
        DbTransaction transaction,
        TransactionEventData eventData,
        InterceptionResult result,
        CancellationToken cancellationToken = default
    )
    {
        if (Interlocked.Exchange(ref _nextFailure, null) is not { } failure)
            return ValueTask.FromResult(result);

        Interlocked.Increment(ref _failed);

        throw failure();
    }
}
