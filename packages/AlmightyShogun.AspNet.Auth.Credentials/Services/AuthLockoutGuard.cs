using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;

namespace AlmightyShogun.AspNet.Auth.Credentials;

/// <summary>
/// Manages account lockout attempts across password and two-factor authentication.
/// </summary>
///
/// <typeparam name="TUser">The application's user entity.</typeparam>
/// <param name="contextFactory">Creates the contexts the lockout statements run on.</param>
/// <param name="credentialOptions">The credential authentication options.</param>
///
/// <remarks>
/// Attempts are reserved before credential checks to limit concurrent guesses.
/// Guarded database updates coordinate competing requests without raising isolation levels.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.1.0</since>
internal sealed class AuthLockoutGuard<TUser>(
    IAuthDbContextFactory<TUser> contextFactory,
    IOptions<AuthCredentialsOptions> credentialOptions
) where TUser : AuthUser
{
    /// <summary>
    /// The maximum inserts of a first lockout record before an unexplained insert failure is rethrown.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private const int _firstAttemptInserts = 3;

    /// <summary>
    /// The maximum reservation rounds before a lockout record that keeps changing is reported as a conflict.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private const int _reservationAttempts = 3;

    /// <summary>
    /// Reserves an authentication attempt or rejects an exhausted failure budget.
    /// </summary>
    ///
    /// <param name="userId">The user's database identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="AccountLockedException">
    /// The account is locked or has exhausted its available attempts.
    /// </exception>
    /// <exception cref="ConcurrentSessionUpdateException">
    /// Concurrent changes to the lockout record outlasted every reservation round.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// <para>
    /// Reserving before verification prevents concurrent guesses from bypassing
    /// the failure limit. Successful authentication clears the counter, while
    /// a correct password or code followed by a failed sign-in, or a password check awaiting 2FA or on a disabled
    /// account, releases only its own attempt. Must run outside a transaction; see <see cref="TryClaimFirstAttemptAsync"/>.
    /// </para>
    /// <para>
    /// A claim that fails although the account is not locked, because a concurrent release or clear changed the record,
    /// starts the reservation over, up to <see cref="_reservationAttempts"/> rounds.
    /// </para>
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public async Task ReserveAttemptAsync(int userId, CancellationToken cancellationToken)
    {
        LockoutOptions options = credentialOptions.Value.Lockout;

        if (!options.Enabled) return;

        int maximum = options.MaxFailedAttempts;

        await using AuthDbContext<TUser> database = contextFactory.Create();

        for (var reservation = 1;; reservation++)
        {
            DateTimeOffset now = DateTimeOffset.UtcNow;
            DateTimeOffset lockoutEnd = now.AddMinutes(options.DurationMinutes);

            await database.UserLockouts
                .Where(candidate => candidate.UserId == userId && candidate.LockoutEnd != null && candidate.LockoutEnd <= now)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(candidate => candidate.AccessFailedCount, 0)
                        .SetProperty(candidate => candidate.LockoutEnd, (DateTimeOffset?)null),
                    cancellationToken
                );

            if (await TryClaimAttemptAsync(database, userId, maximum, lockoutEnd, cancellationToken)) return;
            if (await TryClaimFirstAttemptAsync(database, userId, maximum, lockoutEnd, cancellationToken)) return;
            if (await TryClaimAttemptAsync(database, userId, maximum, lockoutEnd, cancellationToken)) return;

            if (await ResolveLockoutEndAsync(database, userId, maximum, lockoutEnd, now, cancellationToken) is { } activeLockoutEnd)
                throw new AccountLockedException(activeLockoutEnd);

            if (reservation >= _reservationAttempts)
                throw new ConcurrentSessionUpdateException();
        }
    }

    /// <summary>
    /// Releases a reserved attempt without clearing previous failures.
    /// </summary>
    ///
    /// <param name="userId">The user's database identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Used when a password check succeeds but two-factor authentication
    /// is still required or the account is disabled, or when sign-in fails after a correct password or code.
    /// Decrements the count, clearing the lockout once the count drops below the limit, then deletes the row if no
    /// failures remain. Concurrent releases each remove exactly one attempt.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.1.0</since>
    public async Task ReleaseAttemptAsync(int userId, CancellationToken cancellationToken)
    {
        LockoutOptions options = credentialOptions.Value.Lockout;

        if (!options.Enabled) return;

        int maximum = options.MaxFailedAttempts;

        await using AuthDbContext<TUser> database = contextFactory.Create();

        // Each update assigns only constants or a column from its own value, so the result does not depend on whether
        // the provider evaluates assignments simultaneously or left to right, as MySQL and MariaDB do.
        int unlocked = await database.UserLockouts
            .Where(candidate => candidate.UserId == userId && candidate.AccessFailedCount > 0)
            .Where(candidate => candidate.AccessFailedCount <= maximum)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(candidate => candidate.AccessFailedCount, candidate => candidate.AccessFailedCount - 1)
                    .SetProperty(candidate => candidate.LockoutEnd, (DateTimeOffset?)null),
                cancellationToken
            );

        if (unlocked is 1)
        {
            // Deleting only after the decrement keeps concurrent releases exact; a reservation that raises the count
            // again in between keeps the row.
            await database.UserLockouts
                .Where(candidate => candidate.UserId == userId && candidate.AccessFailedCount <= 0)
                .ExecuteDeleteAsync(cancellationToken);

            return;
        }

        await database.UserLockouts
            .Where(candidate => candidate.UserId == userId && candidate.AccessFailedCount > maximum)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(candidate => candidate.AccessFailedCount, candidate => candidate.AccessFailedCount - 1),
                cancellationToken
            );
    }

    /// <summary>
    /// Clears the user's failed authentication attempts and lockout.
    /// </summary>
    ///
    /// <param name="userId">The user's database identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Called after successful authentication, including completion of 2FA.
    /// Deletes the lockout row even when lockout is disabled.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    public async Task ClearLockoutAsync(int userId, CancellationToken cancellationToken)
    {
        await using AuthDbContext<TUser> database = contextFactory.Create();

        await database.UserLockouts
            .Where(candidate => candidate.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken);
    }

    /// <summary>
    /// Reserves an attempt against an existing lockout record, locking the account when it takes the last allowed attempt.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="userId">The user's database identifier.</param>
    /// <param name="maximum">The maximum failed attempts.</param>
    /// <param name="lockoutEnd">The lockout expiration timestamp.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>True if an attempt was reserved; otherwise, false.</returns>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static async Task<bool> TryClaimAttemptAsync(
        AuthDbContext<TUser> database,
        int userId,
        int maximum,
        DateTimeOffset lockoutEnd,
        CancellationToken cancellationToken
    )
    {
        int last = maximum - 1;

        // Each update assigns only constants or a column from its own value, so the result does not depend on whether
        // the provider evaluates assignments simultaneously or left to right, as MySQL and MariaDB do.
        int claimed = await database.UserLockouts
            .Where(candidate => candidate.UserId == userId)
            .Where(candidate => candidate.LockoutEnd == null && candidate.AccessFailedCount < last)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(candidate => candidate.AccessFailedCount, candidate => candidate.AccessFailedCount + 1),
                cancellationToken
            );

        if (claimed is 1)
            return true;

        int exhausted = await database.UserLockouts
            .Where(candidate => candidate.UserId == userId)
            .Where(candidate => candidate.LockoutEnd == null && candidate.AccessFailedCount == last)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(candidate => candidate.AccessFailedCount, maximum)
                    .SetProperty(candidate => candidate.LockoutEnd, lockoutEnd),
                cancellationToken
            );

        return exhausted is 1;
    }

    /// <summary>
    /// Creates the first lockout record when no failure history exists.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="userId">The user's database identifier.</param>
    /// <param name="maximum">The maximum failed attempts.</param>
    /// <param name="lockoutEnd">The lockout expiration timestamp.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>True if the record was inserted; otherwise, false.</returns>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// The unique user constraint resolves competing inserts.
    /// A <see cref="DbUpdateException"/> counts as an unsuccessful claim when another lockout row for the user now
    /// exists. With no row, as when a concurrent sign-in deletes it, the insert is retried up to
    /// <see cref="_firstAttemptInserts"/> times before the exception is rethrown. Must run outside a transaction: inside
    /// one, the failed insert can abort it on some providers, and the existence check may read a snapshot that misses
    /// the competing row.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private async Task<bool> TryClaimFirstAttemptAsync(
        AuthDbContext<TUser> database,
        int userId,
        int maximum,
        DateTimeOffset lockoutEnd,
        CancellationToken cancellationToken
    )
    {
        for (var insert = 1;; insert++)
        {
            UserLockout lockout = new()
            {
                UserId = userId,
                AccessFailedCount = 1,
                LockoutEnd = maximum <= 1 ? lockoutEnd : null
            };

            try
            {
                // Inserts on a context of its own, so a failed insert stays out of the next one.
                await using AuthDbContext<TUser> insertContext = contextFactory.Create();

                insertContext.UserLockouts.Add(lockout);

                await insertContext.SaveChangesAsync(cancellationToken);

                return true;
            }
            catch (DbUpdateException)
            {
                bool existingLockout = await database.UserLockouts
                    .AsNoTracking()
                    .AnyAsync(candidate => candidate.UserId == userId, cancellationToken);

                if (existingLockout)
                    return false;

                if (insert >= _firstAttemptInserts) throw;
            }
        }
    }

    /// <summary>
    /// Retrieves or establishes the expiration of an exhausted lockout.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="userId">The user's database identifier.</param>
    /// <param name="maximum">The maximum failed attempts.</param>
    /// <param name="lockoutEnd">The lockout expiration timestamp set on an exhausted record without one.</param>
    /// <param name="now">The time an active lockout must end after.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>The active lockout expiration, or <c>null</c> when the account is not locked.</returns>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Sets an expiration only on a record at or above the limit, which includes one left over by a reduced limit. A
    /// record that a concurrent release took below the limit, or a clear deleted, stays unlocked.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static async Task<DateTimeOffset?> ResolveLockoutEndAsync(
        AuthDbContext<TUser> database,
        int userId,
        int maximum,
        DateTimeOffset lockoutEnd,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        await database.UserLockouts
            .Where(candidate => candidate.UserId == userId && candidate.LockoutEnd == null)
            .Where(candidate => candidate.AccessFailedCount >= maximum)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(candidate => candidate.LockoutEnd, lockoutEnd),
                cancellationToken
            );

        UserLockout? lockout = await database.UserLockouts
            .AsNoTracking()
            .FirstOrDefaultAsync(candidate => candidate.UserId == userId, cancellationToken);

        return lockout?.LockoutEnd is { } end && end > now ? end : null;
    }
}
