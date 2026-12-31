using System.Linq.Expressions;
using Microsoft.AspNetCore.Http;
using AlmightyShogun.AspNet.Core;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Logging;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore.Storage;

namespace AlmightyShogun.AspNet.Auth.Credentials;

/// <summary>
/// Creates, refreshes, and revokes authentication sessions.
/// </summary>
///
/// <typeparam name="TUser">The application's user entity.</typeparam>
/// <param name="contextFactory">Creates the contexts the session reads and writes run on.</param>
/// <param name="authOptions">The JWT authentication options.</param>
/// <param name="credentialOptions">The credential and session lifetime options.</param>
/// <param name="appHostResolver">Resolves the current application host.</param>
/// <param name="tokenGenerator">Generates signed access tokens.</param>
/// <param name="logger">Logs refresh-token replay detection.</param>
/// <param name="transactionRunner">Runs the refresh transactions.</param>
/// <param name="userTracker">Tracks the users that refreshes return.</param>
/// <param name="transactionGuard">Refuses a call while the caller holds an open transaction.</param>
///
/// <remarks>
/// Refresh tokens rotate on renewal and keep the session's key, which is stored as a hash. Reuse of the most recently
/// replaced token outside <see cref="AuthSessionDefaults.RotationGrace"/>, or of an older token that carries the session's
/// key, revokes every session of the user once; reuse of the replaced token within the grace is rejected without revocation.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class AuthSessionService<TUser>(
    IAuthDbContextFactory<TUser> contextFactory,
    IOptions<AuthOptions> authOptions,
    IOptions<AuthCredentialsOptions> credentialOptions,
    IAppHostResolver appHostResolver,
    IAuthTokenGenerator tokenGenerator,
    ILogger<AuthSessionService<TUser>> logger,
    AuthTransactionRunner<TUser> transactionRunner,
    AuthUserTracker<TUser> userTracker,
    AuthCallerTransactionGuard<TUser> transactionGuard
) : IAuthSessionService<TUser> where TUser : AuthUser
{
    /// <summary>
    /// The length of a session key: the Base64Url form of 16 bytes.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private const int _tokenKeyLength = 22;

    /// <summary>
    /// The character between a refresh token's session key and its secret, which Base64Url never contains.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private const char _tokenKeySeparator = '.';

    /// <inheritdoc />
    public async Task<AuthSessionResult<TUser>> RefreshSessionAsync(
        string refreshToken,
        HttpContext httpContext,
        CancellationToken cancellationToken = default
    )
    {
        transactionGuard.EnsureNoTransaction(nameof(RefreshSessionAsync));

        AuthSessionResult<TUser>? result = null;

        await transactionRunner.RetryAsync(async database =>
        {
            result = await RefreshSessionOnceAsync(database, refreshToken, httpContext, cancellationToken);

            return true;
        }, cancellationToken);

        return await userTracker.TrackAsync(result!, cancellationToken);
    }

    /// <inheritdoc />
    public async Task RevokeSessionAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        transactionGuard.EnsureNoTransaction(nameof(RevokeSessionAsync));

        string refreshTokenHash = TokenHasher.Hash(refreshToken);

        await using AuthDbContext<TUser> database = contextFactory.Create();

        await database.UserSessions
            .Where(session => session.RefreshTokenHash == refreshTokenHash && !session.IsRevoked)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.IsRevoked, true), cancellationToken);
    }

    /// <inheritdoc />
    public async Task<AuthSessionResult<TUser>> CreateSessionAsync(
        TUser user,
        string? app,
        ClientContext context,
        CancellationToken cancellationToken = default
    )
    {
        transactionGuard.EnsureNoTransaction(nameof(CreateSessionAsync));

        await using AuthDbContext<TUser> database = contextFactory.Create();

        return await CreateSessionAsync(database, user, app, context, cancellationToken);
    }

    /// <summary>
    /// Creates a random session key.
    /// </summary>
    ///
    /// <returns>The Base64Url form of 16 random bytes.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static string CreateTokenKey() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(16));

    /// <summary>
    /// Creates a refresh token for a session key.
    /// </summary>
    ///
    /// <param name="tokenKey">The session's key.</param>
    ///
    /// <returns>The key, a separator, and the Base64Url form of 64 random bytes.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static string CreateRefreshToken(string tokenKey)
        => $"{tokenKey}{_tokenKeySeparator}{WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(64))}";

    /// <summary>
    /// Attempts to read the session key from a refresh token.
    /// </summary>
    ///
    /// <param name="refreshToken">The presented refresh token.</param>
    /// <param name="tokenKey">The session key, or an empty string when the token has none.</param>
    ///
    /// <returns><c>true</c> if the token starts with a well-formed key; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool TryReadTokenKey(string refreshToken, out string tokenKey)
    {
        tokenKey = string.Empty;

        int separator = refreshToken.IndexOf(_tokenKeySeparator);

        if (separator is not _tokenKeyLength)
            return false;

        ReadOnlySpan<char> candidate = refreshToken.AsSpan(0, separator);

        foreach (char character in candidate)
        {
            if (!char.IsAsciiLetterOrDigit(character) && character is not '-' and not '_')
                return false;
        }

        tokenKey = candidate.ToString();

        return true;
    }

    /// <summary>
    /// Makes one transactional attempt at rotating a session's refresh token and issuing new authentication tokens.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="refreshToken">The plaintext refresh token, matched by hash.</param>
    /// <param name="httpContext">The request context used for client information.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>The renewed tokens and their associated user.</returns>
    ///
    /// <exception cref="AlmightyShogun.AspNet.Auth.UnknownAppException">
    /// The request does not resolve to a configured application.
    /// </exception>
    /// <exception cref="InvalidSessionException">
    /// The session is invalid, expired, revoked, outside its application scope, or past its absolute lifetime, or a
    /// concurrent rotation claimed it first.
    /// </exception>
    /// <exception cref="AccountDisabledException">The account is disabled.</exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// A write conflict on the rotation counts as a concurrent rotation. A deadlock propagates for the caller to retry,
    /// since it rolled the transaction back without rotating anything.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private async Task<AuthSessionResult<TUser>> RefreshSessionOnceAsync(
        AuthDbContext<TUser> database,
        string refreshToken,
        HttpContext httpContext,
        CancellationToken cancellationToken
    )
    {
        await using IDbContextTransaction transaction = await database.Database.BeginTransactionAsync(cancellationToken);

        string? app = appHostResolver.Resolve();
        string refreshTokenHash = TokenHasher.Hash(refreshToken);

        ClientContext clientContext = httpContext.GetClientContext();

        DateTimeOffset now = DateTimeOffset.UtcNow;

        IQueryable<UserSession> query = database.UserSessions.AsNoTracking()
            .Where(session => session.RefreshTokenHash == refreshTokenHash)
            .Where(session => !session.IsRevoked && session.ExpiresAt > now);

        if (app is not null)
        {
            query = query.Where(session => session.App == app);
        }

        UserSession? session = await query.FirstOrDefaultAsync(cancellationToken);

        if (session is null || !session.IsActive)
        {
            await transaction.RollbackAsync(cancellationToken);
            await SaveRevocationsAsync(database, refreshToken, refreshTokenHash, cancellationToken);

            throw new InvalidSessionException();
        }

        if (IsPastAbsoluteLifetime(session, now))
            throw new InvalidSessionException();

        TUser user = await GetUserAsync(database, user => user.Id == session.UserId, cancellationToken);

        if (!user.IsActive)
            throw new AccountDisabledException();

        // The presented token carries the key the session stores the hash of. A session created before tokens carried a key gets
        // one now, so its holder keeps the session.
        string tokenKey = session.TokenKey is not null
                          && TryReadTokenKey(refreshToken, out string presentedKey)
                          && TokenHasher.Hash(presentedKey) == session.TokenKey ? presentedKey : CreateTokenKey();

        string newRefreshToken = CreateRefreshToken(tokenKey);

        bool rotated;

        try
        {
            rotated = await RotateSessionAsync(database, session, tokenKey, newRefreshToken, clientContext, cancellationToken);

            if (rotated)
            {
                await transaction.CommitAsync(cancellationToken);
            }
        }
        catch (Exception exception) when (ConcurrencyConflict.IsConflict(exception) && !ConcurrencyConflict.IsDeadlock(exception))
        {
            rotated = false;
        }

        if (rotated)
        {
            return new AuthSessionResult<TUser>
            {
                User = user,
                RefreshToken = newRefreshToken,
                AccessToken = tokenGenerator.Generate(AuthClaimFactory.Create(user, app), app).Token
            };
        }

        await transaction.RollbackAsync(cancellationToken);

        throw new InvalidSessionException();
    }

    /// <summary>
    /// Retrieves a matching user.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="predicate">The user lookup predicate.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>The matching user, read without tracking.</returns>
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
    /// Atomically rotates a session's refresh token.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="session">The session being renewed.</param>
    /// <param name="tokenKey">The session's key, stored on the session as its hash.</param>
    /// <param name="newRefreshToken">The replacement refresh token.</param>
    /// <param name="clientContext">The current client metadata.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>True if rotation succeeded; otherwise, false.</returns>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Guards the update with the existing concurrency token, refresh-token hash,
    /// revocation status, and expiry. Stores the replaced hash for replay detection
    /// and caps the new expiry at the absolute session lifetime.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private async Task<bool> RotateSessionAsync(
        AuthDbContext<TUser> database,
        UserSession session,
        string tokenKey,
        string newRefreshToken,
        ClientContext clientContext,
        CancellationToken cancellationToken
    )
    {
        // Truncates before parsing, so the parser's cost does not grow with a crafted header.
        string? rawUserAgent = ColumnValue.Truncate(clientContext.UserAgent, 512);

        UserAgent userAgent = UserAgent.Parse(rawUserAgent ?? string.Empty);

        string? os = ColumnValue.Truncate(userAgent.Os, 256);
        string? device = ColumnValue.Truncate(userAgent.Device, 256);
        string? browser = ColumnValue.Truncate(userAgent.Browser, 256);
        string? ipAddress = ColumnValue.Truncate(clientContext.IpAddress, 45);

        string previousRefreshTokenHash = session.RefreshTokenHash;
        string newRefreshTokenHash = TokenHasher.Hash(newRefreshToken);
        string tokenKeyHash = TokenHasher.Hash(tokenKey);

        var concurrencyToken = Guid.NewGuid();

        DateTimeOffset rotatedAt = DateTimeOffset.UtcNow;
        DateTimeOffset expiresAt = CapToAbsoluteLifetime(session, rotatedAt.Add(TimeSpan.FromDays(authOptions.Value.RefreshTokenDays)));

        int affectedRows = await database.UserSessions
            .Where(candidate =>
                candidate.Id == session.Id &&
                candidate.ConcurrencyToken == session.ConcurrencyToken &&
                !candidate.IsRevoked &&
                candidate.ExpiresAt > rotatedAt &&
                candidate.RefreshTokenHash == previousRefreshTokenHash)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(candidate => candidate.Os, os)
                    .SetProperty(candidate => candidate.Device, device)
                    .SetProperty(candidate => candidate.Browser, browser)
                    .SetProperty(candidate => candidate.LastActiveAt, rotatedAt)
                    .SetProperty(candidate => candidate.IpAddress, ipAddress)
                    .SetProperty(candidate => candidate.UserAgent, rawUserAgent)
                    .SetProperty(candidate => candidate.TokenKey, tokenKeyHash)
                    .SetProperty(candidate => candidate.PreviousRefreshTokenHash, previousRefreshTokenHash)
                    .SetProperty(candidate => candidate.RefreshTokenHash, newRefreshTokenHash)
                    .SetProperty(candidate => candidate.ConcurrencyToken, concurrencyToken)
                    .SetProperty(candidate => candidate.ExpiresAt, expiresAt),
                cancellationToken
            );

        return affectedRows is 1;
    }

    /// <summary>
    /// Detects reuse of a rotated refresh token and revokes the user's sessions.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="refreshToken">The presented refresh token, whose session key identifies an older token of a session.</param>
    /// <param name="refreshTokenHash">The presented refresh-token hash.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>True if replay was detected; otherwise, false.</returns>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// A match of the previous-token hash decides alone, and is only refused within the rotation grace period after the
    /// session's last refresh; otherwise a token with a session's key but not its current hash is an older token, which
    /// always revokes. A revocation clears the session's key hash and previous-token hash, so it happens once.
    /// Detection applies even to revoked sessions, and changes remain subject to the caller's transaction.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private async Task<bool> DetectTokenReuseAsync(
        AuthDbContext<TUser> database,
        string refreshToken,
        string refreshTokenHash,
        CancellationToken cancellationToken
    )
    {
        UserSession? rotated = await database.UserSessions.AsNoTracking()
            .FirstOrDefaultAsync(session => session.PreviousRefreshTokenHash == refreshTokenHash, cancellationToken);

        if (rotated is not null)
        {
            if (DateTimeOffset.UtcNow - rotated.LastActiveAt <= AuthSessionDefaults.RotationGrace)
                return false;

            await RevokeEverySessionAsync(database, rotated.UserId, cancellationToken);
            await ForgetReusedSessionAsync(database, rotated.Id, cancellationToken);

            return true;
        }

        if (!TryReadTokenKey(refreshToken, out string tokenKey))
            return false;

        string tokenKeyHash = TokenHasher.Hash(tokenKey);

        // A token with the key of a session but not its current hash is an older token of that session.
        var keyed = await database.UserSessions.AsNoTracking()
            .Where(session => session.TokenKey == tokenKeyHash && session.RefreshTokenHash != refreshTokenHash)
            .Select(session => new { session.Id, session.UserId })
            .FirstOrDefaultAsync(cancellationToken);

        // No grace here: it runs from the last refresh, so a thief who keeps refreshing would keep an older token inside it.
        if (keyed is null)
            return false;

        await RevokeEverySessionAsync(database, keyed.UserId, cancellationToken);
        await ForgetReusedSessionAsync(database, keyed.Id, cancellationToken);

        return true;
    }

    /// <summary>
    /// Logs a detected refresh-token reuse and revokes every active session of the user.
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
    /// <since>Unreleased</since>
    private async Task RevokeEverySessionAsync(AuthDbContext<TUser> database, int userId, CancellationToken cancellationToken)
    {
        logger.LogWarning("Refresh token reuse detected for user {UserId}; revoking every session for that user", userId);

        await database.UserSessions
            .Where(session => session.UserId == userId && !session.IsRevoked)
            .ExecuteUpdateAsync(setters => setters.SetProperty(session => session.IsRevoked, true), cancellationToken);
    }

    /// <summary>
    /// Clears the session key and previous-token hash of a session whose token reuse was detected.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="sessionId">The session's database identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static async Task ForgetReusedSessionAsync(AuthDbContext<TUser> database, int sessionId, CancellationToken cancellationToken)
        => await database.UserSessions
            .Where(session => session.Id == sessionId)
            .ExecuteUpdateAsync(
                // Clears both columns a reused token is recognised by, so presenting it or any other token of the session again
                // revokes nothing, not even the sessions the user opens afterwards.
                setters => setters
                    .SetProperty(session => session.TokenKey, (string?)null)
                    .SetProperty(session => session.PreviousRefreshTokenHash, (string?)null),
                cancellationToken
            );

    /// <summary>
    /// Persists replay-triggered session revocations with bounded retries.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="refreshToken">The rejected refresh token.</param>
    /// <param name="refreshTokenHash">The rejected refresh-token hash.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Retries the entire transaction after concurrency conflicts to observe
    /// newly rotated sessions. Stops after
    /// <see cref="AuthSessionDefaults.RevocationSaveAttempts"/> attempts and
    /// logs a failure if revocations cannot be committed.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.1.0</since>
    private async Task SaveRevocationsAsync(
        AuthDbContext<TUser> database,
        string refreshToken,
        string refreshTokenHash,
        CancellationToken cancellationToken
    )
    {
        for (var attempt = 1;; attempt++)
        {
            try
            {
                await using IDbContextTransaction transaction = await database.Database.BeginTransactionAsync(cancellationToken);

                if (!await DetectTokenReuseAsync(database, refreshToken, refreshTokenHash, cancellationToken)) return;

                await transaction.CommitAsync(cancellationToken);

                return;
            }
            catch (Exception exception) when (ConcurrencyConflict.IsConflict(exception))
            {
                if (attempt < AuthSessionDefaults.RevocationSaveAttempts) continue;

                logger.LogError(
                    exception,
                    "Refresh token reuse revocations abandoned after {Attempts} attempts; the user's sessions stand",
                    attempt
                );

                return;
            }
        }
    }

    /// <summary>
    /// Checks whether a session has reached its absolute lifetime.
    /// </summary>
    ///
    /// <param name="session">The session to check.</param>
    /// <param name="now">The time used for the comparison.</param>
    ///
    /// <returns>True if the absolute lifetime has expired; otherwise, false.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.1.0</since>
    private bool IsPastAbsoluteLifetime(UserSession session, DateTimeOffset now)
    {
        if (credentialOptions.Value.AbsoluteSessionLifetimeDays is not { } days)
            return false;

        return session.CreatedAt.AddDays(days) <= now;
    }

    /// <summary>
    /// Limits a session's expiry to its absolute lifetime.
    /// </summary>
    ///
    /// <param name="session">The session whose lifetime is being capped.</param>
    /// <param name="proposedExpiry">The expiry before applying the absolute limit.</param>
    ///
    /// <returns>The earlier of the proposed expiry and the absolute lifetime.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private DateTimeOffset CapToAbsoluteLifetime(UserSession session, DateTimeOffset proposedExpiry)
    {
        if (credentialOptions.Value.AbsoluteSessionLifetimeDays is not { } days)
            return proposedExpiry;

        DateTimeOffset absoluteEnd = session.CreatedAt.AddDays(days);

        return proposedExpiry > absoluteEnd ? absoluteEnd : proposedExpiry;
    }

    /// <summary>
    /// Creates an authenticated session on a context and issues access and refresh tokens.
    /// </summary>
    ///
    /// <param name="database">The context to run on, such as the one of the caller's transaction.</param>
    /// <param name="user">The user receiving the session, which must not be tracked by <paramref name="database"/>.</param>
    /// <param name="app">The application scope, or <c>null</c> when unscoped.</param>
    /// <param name="context">The client information recorded for the session.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>The issued tokens and their associated user.</returns>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Deletes the user's expired sessions and saves the new one, but does not start a transaction.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    internal async Task<AuthSessionResult<TUser>> CreateSessionAsync(
        AuthDbContext<TUser> database,
        TUser user,
        string? app,
        ClientContext context,
        CancellationToken cancellationToken
    )
    {
        string tokenKey = CreateTokenKey();
        string refreshToken = CreateRefreshToken(tokenKey);

        DateTimeOffset now = DateTimeOffset.UtcNow;

        await database.UserSessions
            .Where(session => session.UserId == user.Id && session.ExpiresAt <= now)
            .ExecuteDeleteAsync(cancellationToken);

        // Truncates before parsing, so the parser's cost does not grow with a crafted header.
        string? rawUserAgent = ColumnValue.Truncate(context.UserAgent, 512);

        UserAgent userAgent = UserAgent.Parse(rawUserAgent ?? string.Empty);

        UserSession session = new()
        {
            UserId = user.Id,
            App = app,
            Os = ColumnValue.Truncate(userAgent.Os, 256),
            Device = ColumnValue.Truncate(userAgent.Device, 256),
            Browser = ColumnValue.Truncate(userAgent.Browser, 256),
            IpAddress = ColumnValue.Truncate(context.IpAddress, 45),
            UserAgent = rawUserAgent,
            TokenKey = TokenHasher.Hash(tokenKey),
            RefreshTokenHash = TokenHasher.Hash(refreshToken)
        };

        session.ExpiresAt = CapToAbsoluteLifetime(
            session,
            DateTimeOffset.UtcNow.Add(TimeSpan.FromDays(authOptions.Value.RefreshTokenDays))
        );

        database.UserSessions.Add(session);

        await database.SaveChangesAsync(cancellationToken);

        return new AuthSessionResult<TUser>
        {
            User = user,
            RefreshToken = refreshToken,
            AccessToken = tokenGenerator.Generate(AuthClaimFactory.Create(user, app), app).Token
        };
    }
}
