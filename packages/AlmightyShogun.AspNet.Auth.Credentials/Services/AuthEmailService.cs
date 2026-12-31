using System.Linq.Expressions;
using Microsoft.Extensions.Options;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore.Storage;

namespace AlmightyShogun.AspNet.Auth.Credentials;

/// <summary>
/// Issues and redeems tokens for email verification and email changes.
/// </summary>
///
/// <typeparam name="TUser">The application's user entity.</typeparam>
/// <param name="contextFactory">Creates the contexts the token reads and writes run on.</param>
/// <param name="credentialOptions">The credential authentication options.</param>
/// <param name="transactionRunner">Runs the token transactions.</param>
/// <param name="transactionGuard">Refuses a call while the caller holds an open transaction.</param>
///
/// <remarks>
/// Records email verification without enforcing it during authentication.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.1.0</since>
internal sealed class AuthEmailService<TUser>(
    IAuthDbContextFactory<TUser> contextFactory,
    IOptions<AuthCredentialsOptions> credentialOptions,
    AuthTransactionRunner<TUser> transactionRunner,
    AuthCallerTransactionGuard<TUser> transactionGuard
) : IAuthEmailService where TUser : AuthUser
{
    /// <inheritdoc />
    public async Task<string> RequestVerificationAsync(Guid identifier, CancellationToken cancellationToken = default)
    {
        transactionGuard.EnsureNoTransaction(nameof(RequestVerificationAsync));

        TUser user;

        await using (AuthDbContext<TUser> database = contextFactory.Create())
        {
            user = await GetUserAsync(database, authUser => authUser.Identifier == identifier, cancellationToken);
        }

        return await IssueTokenAsync(user, user.Email, EmailVerificationPurpose.Registration, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<string> RequestEmailChangeAsync(Guid identifier, string newEmail, CancellationToken cancellationToken = default)
    {
        transactionGuard.EnsureNoTransaction(nameof(RequestEmailChangeAsync));

        TUser user;

        await using (AuthDbContext<TUser> database = contextFactory.Create())
        {
            user = await GetUserAsync(database, authUser => authUser.Identifier == identifier, cancellationToken);

            await EnsureEmailAvailableAsync(database, newEmail, user.Id, cancellationToken);
        }

        return await IssueTokenAsync(user, newEmail, EmailVerificationPurpose.EmailChange, cancellationToken);
    }

    /// <inheritdoc />
    public async Task CompleteVerificationAsync(
        CompleteEmailVerificationRequest request,
        CancellationToken cancellationToken = default
    )
    {
        transactionGuard.EnsureNoTransaction(nameof(CompleteVerificationAsync));

        await transactionRunner.RetryAsync(async database =>
        {
            EmailVerificationToken verificationToken = await FindActiveTokenAsync(
                database,
                request.Token,
                EmailVerificationPurpose.Registration,
                cancellationToken
            );

            TUser user = await GetUserAsync(database, user => user.Id == verificationToken.UserId, cancellationToken);

            await EnsureTokenAddressCurrentAsync(database, user.Id, verificationToken.Email, cancellationToken);

            await using IDbContextTransaction transaction = await database.Database.BeginTransactionAsync(cancellationToken);

            DateTimeOffset now = DateTimeOffset.UtcNow;

            await SpendTokenAsync(database, verificationToken.Id, now, cancellationToken);
            await MarkEmailVerifiedAsync(database, user.Id, verificationToken.Email, now, cancellationToken);

            await transaction.CommitAsync(cancellationToken);

            return true;
        }, cancellationToken);
    }

    /// <inheritdoc />
    public async Task CompleteEmailChangeAsync(
        CompleteEmailVerificationRequest request,
        string? currentRefreshToken = null,
        CancellationToken cancellationToken = default
    )
    {
        transactionGuard.EnsureNoTransaction(nameof(CompleteEmailChangeAsync));

        await transactionRunner.RetryAsync(async database =>
        {
            EmailVerificationToken verificationToken = await FindActiveTokenAsync(
                database,
                request.Token,
                EmailVerificationPurpose.EmailChange,
                cancellationToken
            );

            TUser user = await GetUserAsync(database, user => user.Id == verificationToken.UserId, cancellationToken);

            await EnsureEmailAvailableAsync(database, verificationToken.Email, user.Id, cancellationToken);

            await using IDbContextTransaction transaction = await database.Database.BeginTransactionAsync(cancellationToken);

            DateTimeOffset now = DateTimeOffset.UtcNow;

            await SpendTokenAsync(database, verificationToken.Id, now, cancellationToken);
            await RetireActiveTokensAsync(database, user.Id, EmailVerificationPurpose.Registration, now, cancellationToken);
            await RetirePasswordResetTokensAsync(database, user.Id, now, cancellationToken);
            await MoveEmailAsync(database, user.Id, verificationToken.Email, now, cancellationToken);
            await RevokeUserSessionsAsync(database, user.Id, cancellationToken, currentRefreshToken);

            await transaction.CommitAsync(cancellationToken);

            return true;
        }, cancellationToken);
    }

    /// <summary>
    /// Retrieves a user matching the specified predicate without tracking.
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
    /// <since>4.1.0</since>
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
    /// Marks the user's current email address as verified.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="userId">The user's database identifier.</param>
    /// <param name="email">The email address being verified.</param>
    /// <param name="verifiedAt">The verification timestamp.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Rejects verification if the user's email has changed.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static async Task MarkEmailVerifiedAsync(
        AuthDbContext<TUser> database,
        int userId,
        string email,
        DateTimeOffset verifiedAt,
        CancellationToken cancellationToken
    )
    {
        int affectedRows = await database.Users
            .Where(user => user.Id == userId && user.Email == email)
            .ExecuteUpdateAsync(setters => setters.SetProperty(user => user.EmailVerifiedAt, verifiedAt), cancellationToken);

        if (affectedRows is not 1)
            throw new InvalidEmailVerificationTokenException();
    }

    /// <summary>
    /// Updates the user's email address and marks it as verified.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="userId">The user's database identifier.</param>
    /// <param name="email">The verified email address.</param>
    /// <param name="verifiedAt">The verification timestamp.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="EmailTakenException">
    /// A concurrent claim of the address violated the unique email index.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// The database's unique email index protects against concurrent claims.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static async Task MoveEmailAsync(
        AuthDbContext<TUser> database,
        int userId,
        string email,
        DateTimeOffset verifiedAt,
        CancellationToken cancellationToken
    )
    {
        try
        {
            await database.Users
                .Where(user => user.Id == userId)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(user => user.Email, email)
                        .SetProperty(user => user.EmailVerifiedAt, verifiedAt),
                    cancellationToken
                );
        }
        catch (Exception exception) when (UniqueViolation.Find(exception) is not null)
        {
            // The update writes no other unique column, so the violation is a concurrent claim of the address.
            throw new EmailTakenException();
        }
    }

    /// <summary>
    /// Ensures another user does not already own the email address.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="email">The email address to check.</param>
    /// <param name="userId">The user excluded from the check.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="EmailTakenException">Another user owns the address as an email address or a username.</exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// This preliminary check does not replace the database's unique constraint on the email column.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.1.0</since>
    private static async Task EnsureEmailAvailableAsync(
        AuthDbContext<TUser> database,
        string email,
        int userId,
        CancellationToken cancellationToken
    )
    {
        bool exists = await database.Users
            .Where(candidate => candidate.Email == email || candidate.Username == email)
            .AnyAsync(candidate => candidate.Id != userId, cancellationToken);

        if (exists)
        {
            throw new EmailTakenException();
        }
    }

    /// <summary>
    /// Ensures the verification token matches the user's current email.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="userId">The user's database identifier.</param>
    /// <param name="email">The email address stored in the token.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="InvalidEmailVerificationTokenException">
    /// The user's email no longer matches the token.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.1.0</since>
    private static async Task EnsureTokenAddressCurrentAsync(
        AuthDbContext<TUser> database,
        int userId,
        string email,
        CancellationToken cancellationToken
    )
    {
        if (!await database.Users.AnyAsync(candidate => candidate.Id == userId && candidate.Email == email, cancellationToken))
            throw new InvalidEmailVerificationTokenException();
    }

    /// <summary>
    /// Issues a new verification token and deletes the user's tokens of the same purpose and their used and expired ones.
    /// </summary>
    ///
    /// <param name="user">The user receiving the token.</param>
    /// <param name="email">The email address to verify.</param>
    /// <param name="purpose">The verification purpose.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>The plaintext token; only its hash is stored.</returns>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Token deletion and issuance share a transaction.
    /// Concurrent requests may still issue multiple active tokens.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.1.0</since>
    private async Task<string> IssueTokenAsync(
        TUser user,
        string email,
        EmailVerificationPurpose purpose,
        CancellationToken cancellationToken
    )
        => await transactionRunner.CommitAsync(async database =>
            {
                DateTimeOffset now = DateTimeOffset.UtcNow;

                await DeleteReplacedTokensAsync(database, user.Id, purpose, now, cancellationToken);

                string token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(48));

                EmailVerificationToken row = new()
                {
                    Email = email,
                    UserId = user.Id,
                    Purpose = purpose,
                    CreatedAt = now,
                    ExpiresAt = now.AddMinutes(credentialOptions.Value.EmailVerificationMinutes),
                    TokenHash = TokenHasher.Hash(token)
                };

                database.EmailVerificationTokens.Add(row);

                await database.SaveChangesAsync(cancellationToken);

                return token;
            },
            null,
            cancellationToken
        );

    /// <summary>
    /// Invalidates unused verification tokens for a user and purpose.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="userId">The user's database identifier.</param>
    /// <param name="purpose">The token purpose to invalidate.</param>
    /// <param name="now">The invalidation timestamp.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Uses a direct database update that bypasses EF Core change tracking.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.1.0</since>
    private static async Task RetireActiveTokensAsync(
        AuthDbContext<TUser> database,
        int userId,
        EmailVerificationPurpose purpose,
        DateTimeOffset now,
        CancellationToken cancellationToken
    ) => await database.EmailVerificationTokens
        .Where(token => token.UserId == userId && token.Purpose == purpose && token.UsedAt == null)
        .ExecuteUpdateAsync(setters => setters.SetProperty(token => token.UsedAt, now), cancellationToken);

    /// <summary>
    /// Deletes a user's verification tokens of a purpose and the used and expired ones of every purpose.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="userId">The user's database identifier.</param>
    /// <param name="purpose">The purpose whose tokens are all deleted.</param>
    /// <param name="now">The time expiry is compared with.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Uses a direct database delete within the caller's transaction.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static async Task DeleteReplacedTokensAsync(
        AuthDbContext<TUser> database,
        int userId,
        EmailVerificationPurpose purpose,
        DateTimeOffset now,
        CancellationToken cancellationToken
    ) => await database.EmailVerificationTokens
        .Where(token => token.UserId == userId && (token.Purpose == purpose || token.UsedAt != null || token.ExpiresAt <= now))
        .ExecuteDeleteAsync(cancellationToken);

    /// <summary>
    /// Retrieves an unused, unexpired verification token of the specified purpose.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="token">The plaintext verification token.</param>
    /// <param name="purpose">The required verification purpose.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>The matching token without tracking.</returns>
    ///
    /// <exception cref="InvalidEmailVerificationTokenException">
    /// The token is invalid, expired, used, or belongs to another purpose.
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
    /// <since>4.1.0</since>
    private static async Task<EmailVerificationToken> FindActiveTokenAsync(
        AuthDbContext<TUser> database,
        string token,
        EmailVerificationPurpose purpose,
        CancellationToken cancellationToken
    )
    {
        string tokenHash = TokenHasher.Hash(token);

        DateTimeOffset now = DateTimeOffset.UtcNow;

        EmailVerificationToken? verificationToken = await database.EmailVerificationTokens.AsNoTracking()
            .Where(candidate => candidate.ExpiresAt > now && candidate.Purpose == purpose)
            .Where(candidate => candidate.UsedAt == null && candidate.TokenHash == tokenHash)
            .FirstOrDefaultAsync(cancellationToken);

        return verificationToken ?? throw new InvalidEmailVerificationTokenException();
    }

    /// <summary>
    /// Atomically redeems an unused, unexpired verification token.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="tokenId">The token's database identifier.</param>
    /// <param name="now">The redemption timestamp.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="InvalidEmailVerificationTokenException">
    /// The token has expired or was already redeemed.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// The guarded update prevents concurrent redemption of the same token.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.1.0</since>
    private static async Task SpendTokenAsync(
        AuthDbContext<TUser> database,
        int tokenId,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        int affectedRows = await database.EmailVerificationTokens
            .Where(token => token.Id == tokenId && token.UsedAt == null && token.ExpiresAt > now)
            .ExecuteUpdateAsync(setters => setters.SetProperty(token => token.UsedAt, now), cancellationToken);

        if (affectedRows is not 1)
            throw new InvalidEmailVerificationTokenException();
    }

    /// <summary>
    /// Invalidates the user's outstanding password reset token.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="userId">The user's database identifier.</param>
    /// <param name="now">The invalidation timestamp.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// The token was sent to the address being replaced.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static async Task RetirePasswordResetTokensAsync(
        AuthDbContext<TUser> database,
        int userId,
        DateTimeOffset now,
        CancellationToken cancellationToken
    ) => await database.PasswordResetTokens
        .Where(token => token.UserId == userId && token.UsedAt == null)
        .ExecuteUpdateAsync(setters => setters.SetProperty(token => token.UsedAt, now), cancellationToken);

    /// <summary>
    /// Revokes a user's active sessions, optionally preserving one.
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
    /// Uses a direct database update and does not modify tracked entities.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.1.0</since>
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
}
