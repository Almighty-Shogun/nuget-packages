using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Linq.Expressions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore.Storage;

namespace AlmightyShogun.AspNet.Auth.Credentials;

/// <summary>
/// Handles password changes and password reset requests.
/// </summary>
///
/// <typeparam name="TUser">The application's user entity.</typeparam>
/// <param name="contextFactory">Creates the contexts the password reads and writes run on.</param>
/// <param name="credentialOptions">The credential authentication options.</param>
/// <param name="logger">Logs password reset tokens that could not be issued.</param>
/// <param name="lockoutGuard">Counts wrong current passwords toward the account lockout.</param>
/// <param name="transactionRunner">Runs the password and reset-token transactions.</param>
/// <param name="transactionGuard">Refuses a call while the caller holds an open transaction.</param>
///
/// <remarks>
/// Password changes and resets revoke applicable sessions and invalidate
/// pending two-factor challenges and email-change tokens to prevent authentication using old credentials.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class AuthPasswordService<TUser>(
    IAuthDbContextFactory<TUser> contextFactory,
    IOptions<AuthCredentialsOptions> credentialOptions,
    ILogger<AuthPasswordService<TUser>> logger,
    AuthLockoutGuard<TUser> lockoutGuard,
    AuthTransactionRunner<TUser> transactionRunner,
    AuthCallerTransactionGuard<TUser> transactionGuard
) : IAuthPasswordService where TUser : AuthUser
{
    /// <summary>
    /// The password hasher used for hashing and verification.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly PasswordHasher<TUser> _hasher = new();

    /// <inheritdoc />
    public async Task ChangePasswordAsync(
        Guid identifier,
        ChangePasswordRequest request,
        string? currentRefreshToken = null,
        CancellationToken cancellationToken = default
    )
    {
        transactionGuard.EnsureNoTransaction(nameof(ChangePasswordAsync));

        int userId;

        await using (AuthDbContext<TUser> database = contextFactory.Create())
        {
            userId = (await GetUserAsync(database, candidate => candidate.Identifier == identifier, cancellationToken)).Id;
        }

        if (request.NewPassword != request.ConfirmPassword)
            throw new PasswordMismatchException();

        await lockoutGuard.ReserveAttemptAsync(userId, cancellationToken);

        // Set once the attempt must stay counted, so the catch gives back only the attempt of a correct password.
        var wrongPassword = false;

        try
        {
            await transactionRunner.RetryAsync(async database =>
            {
                // Read again in every attempt, so a retry after a concurrent change checks the password against the new hash.
                TUser user = await GetUserAsync(database, candidate => candidate.Id == userId, cancellationToken);

                string storedPasswordHash = user.Password;

                if (_hasher.VerifyHashedPassword(user, storedPasswordHash, request.CurrentPassword) is PasswordVerificationResult.Failed)
                {
                    wrongPassword = true;

                    throw new InvalidCredentialsException();
                }

                if (_hasher.VerifyHashedPassword(user, storedPasswordHash, request.NewPassword) is not PasswordVerificationResult.Failed)
                    throw new PasswordReusedException();

                string newPasswordHash = _hasher.HashPassword(user, request.NewPassword);

                await using IDbContextTransaction transaction = await database.Database.BeginTransactionAsync(cancellationToken);

                if (!await SetPasswordAsync(database, user.Id, storedPasswordHash, newPasswordHash, cancellationToken))
                    return false;

                await InvalidateActiveTokenAsync(database, user.Id, cancellationToken);
                await RevokeUserSessionsAsync(database, user.Id, cancellationToken, currentRefreshToken);
                await RetireTwoFactorChallengesAsync(database, user.Id, cancellationToken);
                await RetireEmailChangeTokensAsync(database, user.Id, cancellationToken);

                await transaction.CommitAsync(cancellationToken);

                return true;
            }, cancellationToken);
        }
        catch
        {
            if (!wrongPassword)
            {
                await ReleaseAttemptSafelyAsync(userId);
            }

            throw;
        }

        try
        {
            await lockoutGuard.ClearLockoutAsync(userId, CancellationToken.None);
        }
        catch (Exception)
        {
            // The password is changed; a failed clear only leaves the failures counted until the next success.
        }
    }

    /// <inheritdoc />
    public async Task<string?> RequestForgotPasswordAsync(
        ForgotPasswordRequest request,
        string? requestIpAddress = null,
        CancellationToken cancellationToken = default
    )
    {
        transactionGuard.EnsureNoTransaction(nameof(RequestForgotPasswordAsync));

        long startedAt = Stopwatch.GetTimestamp();

        try
        {
            TUser? user;

            await using (AuthDbContext<TUser> database = contextFactory.Create())
            {
                user = await database.Users
                    .AsNoTracking()
                    .FirstOrDefaultAsync(candidate => candidate.Email == request.Email, cancellationToken);
            }

            if (user is null)
                return null;

            string? token;

            try
            {
                token = await CreatePasswordResetTokenAsync(user, requestIpAddress, cancellationToken);
            }
            catch (Exception exception) when (IsDatabaseFailure(exception) && !cancellationToken.IsCancellationRequested)
            {
                // Answers as for an unknown address, so a failed write does not reveal that the account exists.
                logger.LogError(exception, "The password reset token for user {UserId} could not be issued", user.Id);

                return null;
            }

            return token;
        }
        finally
        {
            TimeSpan elapsed = Stopwatch.GetElapsedTime(startedAt);
            TimeSpan minimumDuration = TimeSpan.FromMilliseconds(credentialOptions.Value.ForgotPasswordMinimumMilliseconds);

            if (elapsed < minimumDuration)
            {
                await Task.Delay(minimumDuration - elapsed, CancellationToken.None);
            }
        }
    }

    /// <inheritdoc />
    public async Task CompleteForgotPasswordAsync(CompleteForgotPasswordRequest request, CancellationToken cancellationToken = default)
    {
        transactionGuard.EnsureNoTransaction(nameof(CompleteForgotPasswordAsync));

        await transactionRunner.RetryAsync(async database =>
        {
            PasswordResetToken passwordToken = await FindActiveTokenAsync(database, request.Token, cancellationToken);

            TUser user = await GetUserAsync(database, candidate => candidate.Id == passwordToken.UserId, cancellationToken);

            if (request.NewPassword != request.ConfirmPassword)
                throw new PasswordMismatchException();

            string storedPasswordHash = user.Password;

            if (_hasher.VerifyHashedPassword(user, storedPasswordHash, request.NewPassword) is not PasswordVerificationResult.Failed)
                throw new PasswordReusedException();

            string newPasswordHash = _hasher.HashPassword(user, request.NewPassword);

            await using IDbContextTransaction transaction = await database.Database.BeginTransactionAsync(cancellationToken);

            await ClaimResetTokenAsync(database, passwordToken.Id, passwordToken.TokenHash, cancellationToken);

            if (!await SetPasswordAsync(database, user.Id, storedPasswordHash, newPasswordHash, cancellationToken))
                return false;

            await RevokeUserSessionsAsync(database, user.Id, cancellationToken);
            await RetireTwoFactorChallengesAsync(database, user.Id, cancellationToken);
            await RetireEmailChangeTokensAsync(database, user.Id, cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return true;
        }, cancellationToken);
    }

    /// <summary>
    /// Retrieves a matching user without tracking.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="predicate">The user lookup predicate.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>The matching user.</returns>
    ///
    /// <exception cref="InvalidCredentialsException">No matching user exists.</exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static async Task<TUser> GetUserAsync(
        AuthDbContext<TUser> database,
        Expression<Func<TUser, bool>> predicate,
        CancellationToken cancellationToken
    )
    {
        TUser? user = await database.Users.AsNoTracking().FirstOrDefaultAsync(predicate, cancellationToken);

        return user ?? throw new InvalidCredentialsException();
    }

    /// <summary>
    /// Updates the password only if its previously verified hash is unchanged.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="userId">The user's database identifier.</param>
    /// <param name="verifiedPasswordHash">The previously verified password hash.</param>
    /// <param name="newPasswordHash">The replacement password hash.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>True if updated; otherwise, false for a concurrent change or missing user.</returns>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Uses a guarded database update to prevent overwriting concurrent password changes.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static async Task<bool> SetPasswordAsync(
        AuthDbContext<TUser> database,
        int userId,
        string verifiedPasswordHash,
        string newPasswordHash,
        CancellationToken cancellationToken
    )
    {
        int affectedRows = await database.Users
            .Where(user => user.Id == userId && user.Password == verifiedPasswordHash)
            .ExecuteUpdateAsync(setters => setters.SetProperty(user => user.Password, newPasswordHash), cancellationToken);

        return affectedRows is 1;
    }

    /// <summary>
    /// Atomically redeems an unused, unexpired password reset token.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="tokenId">The token's database identifier.</param>
    /// <param name="tokenHash">The hash of the redeemed token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="InvalidPasswordResetTokenException">
    /// The token has expired, was already redeemed, or was replaced by a newer request.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// The guarded update prevents concurrent redemption of the same token. A newer request reuses the user's row with
    /// a new hash, so the hash guard refuses the token it replaced.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static async Task ClaimResetTokenAsync(
        AuthDbContext<TUser> database,
        int tokenId,
        string tokenHash,
        CancellationToken cancellationToken
    )
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;

        int affectedRows = await database.PasswordResetTokens
            .Where(token => token.Id == tokenId && token.TokenHash == tokenHash)
            .Where(token => token.UsedAt == null && token.ExpiresAt > now)
            .ExecuteUpdateAsync(setters => setters.SetProperty(token => token.UsedAt, now), cancellationToken);

        if (affectedRows is not 1)
            throw new InvalidPasswordResetTokenException();
    }

    /// <summary>
    /// Creates or replaces the user's password reset token.
    /// </summary>
    ///
    /// <param name="user">The user requesting the reset.</param>
    /// <param name="requestIpAddress">The optional request IP address for auditing.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>The plaintext token; only its hash is stored.</returns>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Uses a serializable transaction, retried on a concurrency conflict, to coordinate concurrent token requests
    /// against the unique user constraint. Issuing a new token invalidates the previous one.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private async Task<string> CreatePasswordResetTokenAsync(TUser user, string? requestIpAddress, CancellationToken cancellationToken)
        => await transactionRunner.CommitWithRetryAsync(async database =>
            {
                string token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(48));
                string tokenHash = TokenHasher.Hash(token);
                string? ipAddress = ColumnValue.Truncate(requestIpAddress, 45);

                DateTimeOffset now = DateTimeOffset.UtcNow;
                DateTimeOffset expiresAt = now.AddMinutes(credentialOptions.Value.PasswordResetMinutes);

                // A bulk update instead of a tracked one, since the redemption's bulk update leaves a tracked token stale.
                int replaced = await database.PasswordResetTokens
                    .Where(resetToken => resetToken.UserId == user.Id)
                    .ExecuteUpdateAsync(
                        setters => setters
                            .SetProperty(resetToken => resetToken.UsedAt, (DateTimeOffset?)null)
                            .SetProperty(resetToken => resetToken.CreatedAt, now)
                            .SetProperty(resetToken => resetToken.ExpiresAt, expiresAt)
                            .SetProperty(resetToken => resetToken.TokenHash, tokenHash)
                            .SetProperty(resetToken => resetToken.RequestedIpAddress, ipAddress),
                        cancellationToken
                    );

                if (replaced is not 0)
                    return token;

                PasswordResetToken row = new()
                {
                    UserId = user.Id,
                    CreatedAt = now,
                    ExpiresAt = expiresAt,
                    TokenHash = tokenHash,
                    RequestedIpAddress = ipAddress
                };

                database.PasswordResetTokens.Add(row);

                await database.SaveChangesAsync(cancellationToken);

                return token;
            },
            IsolationLevel.Serializable,
            cancellationToken
        );

    /// <summary>
    /// Determines whether an exception reports a failed database operation rather than a programming error.
    /// </summary>
    ///
    /// <param name="exception">The exception.</param>
    ///
    /// <returns><c>true</c> if the exception reports a database failure; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// Covers provider and save failures, an execution strategy out of retries, a provider strategy reporting a
    /// transient failure, and conflict retries that ran out.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool IsDatabaseFailure(Exception exception) => exception is DbException
        or DbUpdateException
        or RetryLimitExceededException
        or ConcurrentSessionUpdateException
        or InvalidOperationException { InnerException: DbException };

    /// <summary>
    /// Revokes the user's active sessions, optionally preserving one.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="userId">The user's database identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <param name="exceptToken">The refresh token of the session to preserve, if any.</param>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Uses a direct database update without modifying tracked entities.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static async Task RevokeUserSessionsAsync(
        AuthDbContext<TUser> database,
        int userId,
        CancellationToken cancellationToken,
        string? exceptToken = null
    )
    {
        string? exceptTokenHash = exceptToken is null ? null : TokenHasher.Hash(exceptToken);

        DateTimeOffset now = DateTimeOffset.UtcNow;

        await database.UserSessions.Where(session => session.ExpiresAt > now)
            .Where(session => !session.IsRevoked && session.UserId == userId)
            .Where(session => exceptTokenHash == null || session.RefreshTokenHash != exceptTokenHash)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.IsRevoked, true), cancellationToken);
    }

    /// <summary>
    /// Invalidates the user's outstanding password reset token.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="userId">The user's database identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static async Task InvalidateActiveTokenAsync(AuthDbContext<TUser> database, int userId, CancellationToken cancellationToken)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;

        await database.PasswordResetTokens
            .Where(token => token.UserId == userId && token.UsedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(token => token.UsedAt, now), cancellationToken);
    }

    /// <summary>
    /// Invalidates pending two-factor challenges after a password change or reset.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="userId">The user's database identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Prevents completing authentication initiated with an outdated password.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.1.0</since>
    private static async Task RetireTwoFactorChallengesAsync(AuthDbContext<TUser> database, int userId, CancellationToken cancellationToken)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;

        await database.TwoFactorChallenges
            .Where(challenge => challenge.UserId == userId && challenge.UsedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(challenge => challenge.UsedAt, now), cancellationToken);
    }

    /// <summary>
    /// Invalidates the user's unused email-change tokens after a password change or reset.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="userId">The user's database identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Prevents moving the account to an address requested with an outdated password.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static async Task RetireEmailChangeTokensAsync(AuthDbContext<TUser> database, int userId, CancellationToken cancellationToken)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;

        await database.EmailVerificationTokens
            .Where(token => token.UserId == userId && token.Purpose == EmailVerificationPurpose.EmailChange)
            .Where(token => token.UsedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(token => token.UsedAt, now), cancellationToken);
    }

    /// <summary>
    /// Retrieves an unused, unexpired password reset token.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="token">The plaintext reset token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>The matching token without tracking.</returns>
    ///
    /// <exception cref="InvalidPasswordResetTokenException">
    /// The token is invalid, expired, or already used.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Retrieval does not reserve the token; redemption requires a guarded update.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static async Task<PasswordResetToken> FindActiveTokenAsync(
        AuthDbContext<TUser> database,
        string token,
        CancellationToken cancellationToken
    )
    {
        string tokenHash = TokenHasher.Hash(token);
        DateTimeOffset now = DateTimeOffset.UtcNow;

        PasswordResetToken? passwordResetToken = await database.PasswordResetTokens.AsNoTracking()
            .Where(passwordToken => passwordToken.ExpiresAt > now)
            .Where(passwordToken => passwordToken.UsedAt == null && passwordToken.TokenHash == tokenHash)
            .FirstOrDefaultAsync(cancellationToken);

        return passwordResetToken ?? throw new InvalidPasswordResetTokenException();
    }

    /// <summary>
    /// Releases a reserved lockout attempt without letting a failed release replace the caller's outcome.
    /// </summary>
    ///
    /// <param name="userId">The user's database identifier.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private async Task ReleaseAttemptSafelyAsync(int userId)
    {
        try
        {
            await lockoutGuard.ReleaseAttemptAsync(userId, CancellationToken.None);
        }
        catch (Exception)
        {
            // Keeps the caller's outcome; a failed release only leaves the attempt counted.
        }
    }
}
