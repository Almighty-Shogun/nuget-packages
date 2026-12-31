using Microsoft.EntityFrameworkCore;

namespace AlmightyShogun.AspNet.Auth.Credentials;

/// <summary>
/// Limits the wrong two-factor codes of a user, TOTP and recovery codes alike.
/// </summary>
///
/// <typeparam name="TUser">The application's user entity.</typeparam>
/// <param name="contextFactory">Creates the contexts the guess statements run on.</param>
///
/// <remarks>
/// The count is kept on the user's <see cref="UserTwoFactor"/> and holds whether lockout is enabled or not. After
/// <see cref="AuthSessionDefaults.TwoFactorFailedAttempts"/> wrong codes in a row, codes are refused for
/// <see cref="AuthSessionDefaults.TwoFactorBlockDuration"/>. Every statement runs on its own context, outside any transaction.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
internal sealed class AuthTwoFactorAttemptGuard<TUser>(IAuthDbContextFactory<TUser> contextFactory) where TUser : AuthUser
{
    /// <summary>
    /// The maximum reservation rounds before an enrolment that keeps changing is reported as a conflict.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private const int _reservationAttempts = 3;

    /// <summary>
    /// Reserves a guess for a two-factor code before it is checked, or refuses while the user's codes are blocked.
    /// </summary>
    ///
    /// <param name="userId">The user's database identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="AccountLockedException">
    /// The user's codes are blocked.
    /// </exception>
    /// <exception cref="InvalidTwoFactorCodeException">
    /// The user has no enrolment.
    /// </exception>
    /// <exception cref="ConcurrentSessionUpdateException">
    /// Concurrent changes to the enrolment outlasted every reservation round.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// <para>
    /// A block that has ended resets the count first, so the reservation starts a fresh run. Taking the last guess starts no
    /// block; <see cref="RejectAttemptAsync"/> does once that code is wrong, so concurrent guesses cannot refuse a correct
    /// code that reserved earlier.
    /// </para>
    /// <para>
    /// With every guess taken and no block, as when a block failed to start, the reservation starts the block and refuses.
    /// Must run outside a transaction, so a rollback cannot undo the guess.
    /// </para>
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public async Task ReserveAttemptAsync(int userId, CancellationToken cancellationToken)
    {
        const int maximum = AuthSessionDefaults.TwoFactorFailedAttempts;

        await using AuthDbContext<TUser> database = contextFactory.Create();

        IQueryable<UserTwoFactor> enrolment = database.UserTwoFactors.Where(twoFactor => twoFactor.UserId == userId);

        for (var reservation = 1;; reservation++)
        {
            DateTimeOffset now = DateTimeOffset.UtcNow;

            // Each update assigns only constants or a column from its own value, so the result does not depend on whether
            // the provider evaluates assignments simultaneously or left to right, as MySQL and MariaDB do.
            await enrolment
                .Where(twoFactor => twoFactor.BlockedUntil != null && twoFactor.BlockedUntil <= now)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(twoFactor => twoFactor.FailedAttempts, 0)
                        .SetProperty(twoFactor => twoFactor.BlockedUntil, (DateTimeOffset?)null),
                    cancellationToken
                );

            int reserved = await enrolment
                .Where(twoFactor => twoFactor.BlockedUntil == null && twoFactor.FailedAttempts < maximum)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(twoFactor => twoFactor.FailedAttempts, twoFactor => twoFactor.FailedAttempts + 1),
                    cancellationToken
                );

            if (reserved is 1) return;

            // Every guess is taken. Blocks a run whose last guess did not settle, as after a failed block or a crash, so it
            // cannot stay refused without an end.
            await StartBlockAsync(database, userId, now, cancellationToken);

            UserTwoFactor? current = await enrolment.AsNoTracking().FirstOrDefaultAsync(cancellationToken);

            if (current is null)
                throw new InvalidTwoFactorCodeException();

            if (current.BlockedUntil is { } blockedUntil && blockedUntil > now)
                throw new AccountLockedException(blockedUntil);

            if (reservation >= _reservationAttempts)
                throw new ConcurrentSessionUpdateException();
        }
    }

    /// <summary>
    /// Keeps a reserved guess for a wrong code, and starts the block when every guess is taken.
    /// </summary>
    ///
    /// <param name="userId">The user's database identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public async Task RejectAttemptAsync(int userId, CancellationToken cancellationToken)
    {
        await using AuthDbContext<TUser> database = contextFactory.Create();

        await StartBlockAsync(database, userId, DateTimeOffset.UtcNow, cancellationToken);
    }

    /// <summary>
    /// Gives back a reserved guess whose code was not found wrong.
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
    /// Decrements the count and ends any block. Concurrent releases each remove exactly one guess.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public async Task ReleaseAttemptAsync(int userId, CancellationToken cancellationToken)
    {
        await using AuthDbContext<TUser> database = contextFactory.Create();

        // Every reservation stays below the limit, so a released guess always ends the block it may have started.
        await database.UserTwoFactors
            .Where(twoFactor => twoFactor.UserId == userId && twoFactor.FailedAttempts > 0)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(twoFactor => twoFactor.FailedAttempts, twoFactor => twoFactor.FailedAttempts - 1)
                    .SetProperty(twoFactor => twoFactor.BlockedUntil, (DateTimeOffset?)null),
                cancellationToken
            );
    }

    /// <summary>
    /// Resets the user's wrong-code count and ends any block.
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
    /// Called after a correct code, once its unit has committed.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public async Task ClearAttemptsAsync(int userId, CancellationToken cancellationToken)
    {
        await using AuthDbContext<TUser> database = contextFactory.Create();

        await database.UserTwoFactors
            .Where(twoFactor => twoFactor.UserId == userId && (twoFactor.FailedAttempts != 0 || twoFactor.BlockedUntil != null))
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(twoFactor => twoFactor.FailedAttempts, 0)
                    .SetProperty(twoFactor => twoFactor.BlockedUntil, (DateTimeOffset?)null),
                cancellationToken
            );
    }

    /// <summary>
    /// Starts the block on an enrolment whose every guess is taken and that has no block yet.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="userId">The user's database identifier.</param>
    /// <param name="now">The time the block starts.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static async Task StartBlockAsync(
        AuthDbContext<TUser> database,
        int userId,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        const int maximum = AuthSessionDefaults.TwoFactorFailedAttempts;

        DateTimeOffset blockedUntil = now.Add(AuthSessionDefaults.TwoFactorBlockDuration);

        await database.UserTwoFactors
            .Where(twoFactor => twoFactor.UserId == userId && twoFactor.BlockedUntil == null && twoFactor.FailedAttempts >= maximum)
            .ExecuteUpdateAsync(setters => setters.SetProperty(twoFactor => twoFactor.BlockedUntil, blockedUntil), cancellationToken);
    }
}
