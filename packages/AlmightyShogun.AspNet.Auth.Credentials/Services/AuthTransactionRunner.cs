using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace AlmightyShogun.AspNet.Auth.Credentials;

/// <summary>
/// Runs units through the execution strategy, each attempt on a fresh context of its own.
/// </summary>
///
/// <typeparam name="TUser">The application's user entity.</typeparam>
/// <param name="contextFactory">Creates the context of each attempt and the one the strategy comes from.</param>
///
/// <remarks>
/// A retrying strategy, such as <c>EnableRetryOnFailure</c>, refuses a transaction begun outside it and replays the whole
/// unit, so an attempt starts with nothing a failed attempt left tracked. Lockout reservations and releases stay outside
/// every unit, so a replay never counts or releases an attempt twice.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
internal sealed class AuthTransactionRunner<TUser>(IAuthDbContextFactory<TUser> contextFactory) where TUser : AuthUser
{
    /// <summary>
    /// Runs a write in its own transaction and commits it, through the execution strategy.
    /// </summary>
    ///
    /// <typeparam name="T">The write's result.</typeparam>
    /// <param name="write">The write, which runs on the attempt's context and saves its own changes.</param>
    /// <param name="isolationLevel">The transaction's isolation level, or <c>null</c> for the provider's default.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>The result of the committed write.</returns>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public async Task<T> CommitAsync<T>(
        Func<AuthDbContext<TUser>, Task<T>> write,
        IsolationLevel? isolationLevel,
        CancellationToken cancellationToken
    ) => await RunAsync(async database => await CommitOnceAsync(database, write, isolationLevel, cancellationToken), cancellationToken);

    /// <summary>
    /// Runs a write in its own transaction and commits it, retried on a concurrency conflict, through the execution strategy.
    /// </summary>
    ///
    /// <typeparam name="T">The write's result.</typeparam>
    /// <param name="write">The write, which runs on the attempt's context and saves its own changes.</param>
    /// <param name="isolationLevel">The transaction's isolation level, or <c>null</c> for the provider's default.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>The result of the committed attempt.</returns>
    ///
    /// <exception cref="ConcurrentSessionUpdateException">
    /// Every attempt failed with a concurrency conflict, such as a deadlock.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public async Task<T> CommitWithRetryAsync<T>(
        Func<AuthDbContext<TUser>, Task<T>> write,
        IsolationLevel? isolationLevel,
        CancellationToken cancellationToken
    )
    {
        T result = default!;

        await RetryAsync(async database =>
        {
            result = await CommitOnceAsync(database, write, isolationLevel, cancellationToken);

            return true;
        }, cancellationToken);

        return result;
    }

    /// <summary>
    /// Runs a unit through the execution strategy on a fresh context.
    /// </summary>
    ///
    /// <typeparam name="T">The unit's result.</typeparam>
    /// <param name="unit">The unit, which manages its own transaction on the context it receives.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>The result of the run that completed.</returns>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public async Task<T> RunAsync<T>(Func<AuthDbContext<TUser>, Task<T>> unit, CancellationToken cancellationToken)
        => await ExecuteAsync(async () =>
        {
            await using AuthDbContext<TUser> database = contextFactory.Create();

            return await unit(database);
        }, cancellationToken);

    /// <summary>
    /// Runs an attempt through the execution strategy, retried on a concurrency conflict, each try on a fresh context.
    /// </summary>
    ///
    /// <param name="attempt">
    /// The attempt, which manages its own transaction and returns <c>false</c> when a guarded write fails.
    /// </param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="ConcurrentSessionUpdateException">
    /// Every try failed with a concurrency conflict or a failed guarded write.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// The conflict retry runs inside the strategy, so the strategy replays only a failure the conflict retry lets through.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public async Task RetryAsync(Func<AuthDbContext<TUser>, Task<bool>> attempt, CancellationToken cancellationToken)
        => await ExecuteAsync(async () =>
        {
            await ConflictRetry.RunAsync(async () =>
            {
                await using AuthDbContext<TUser> database = contextFactory.Create();

                return await attempt(database);
            });

            return true;
        }, cancellationToken);

    /// <summary>
    /// Runs a unit through the execution strategy of a package context.
    /// </summary>
    ///
    /// <typeparam name="T">The unit's result.</typeparam>
    /// <param name="unit">The unit, which must be safe to run again from its start.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>The result of the run that completed.</returns>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private async Task<T> ExecuteAsync<T>(Func<Task<T>> unit, CancellationToken cancellationToken)
    {
        await using AuthDbContext<TUser> strategyContext = contextFactory.Create();

        return await strategyContext.Database.CreateExecutionStrategy().ExecuteAsync(_ => unit(), cancellationToken);
    }

    /// <summary>
    /// Runs a write in a transaction on a context and commits it.
    /// </summary>
    ///
    /// <typeparam name="T">The write's result.</typeparam>
    /// <param name="database">The context the transaction and the write run on.</param>
    /// <param name="write">The write, which saves its own changes.</param>
    /// <param name="isolationLevel">The transaction's isolation level, or <c>null</c> for the provider's default.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>The result of the write.</returns>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static async Task<T> CommitOnceAsync<T>(
        AuthDbContext<TUser> database,
        Func<AuthDbContext<TUser>, Task<T>> write,
        IsolationLevel? isolationLevel,
        CancellationToken cancellationToken
    )
    {
        await using IDbContextTransaction transaction = isolationLevel is { } level
            ? await database.Database.BeginTransactionAsync(level, cancellationToken)
            : await database.Database.BeginTransactionAsync(cancellationToken);

        T result = await write(database);

        await transaction.CommitAsync(cancellationToken);

        return result;
    }
}
