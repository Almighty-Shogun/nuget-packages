using Microsoft.AspNetCore.Http;
using AlmightyShogun.AspNet.Core;

namespace AlmightyShogun.AspNet.Auth.Credentials;

/// <summary>
/// Creates, refreshes, and revokes individual authentication sessions.
/// </summary>
///
/// <typeparam name="TUser">The application's user entity.</typeparam>
///
/// <remarks>
/// Users may maintain multiple independent refresh-token sessions.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
public interface IAuthSessionService<TUser> where TUser : AuthUser
{
    /// <summary>
    /// Rotates a session's refresh token and issues new authentication tokens.
    /// </summary>
    ///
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
    /// The session is invalid, expired, revoked, outside its application scope,
    /// or has exceeded its absolute lifetime. Also thrown for concurrent
    /// rotation conflicts or detected token replay.
    /// </exception>
    /// <exception cref="AccountDisabledException">The account is disabled.</exception>
    /// <exception cref="ConcurrentSessionUpdateException">
    /// Every attempt at the refresh was lost to a concurrency conflict, such as a deadlock.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// The scope's context has an open transaction, or an ambient transaction exists.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// <para>
    /// Reuse of the immediately previous refresh token more than 30 seconds after the session's last refresh revokes all
    /// user sessions; earlier reuse is refused without revocation. Reuse of an older token of the session always revokes
    /// them. An older token issued before tokens carried the session's key is treated as unknown. A detected reuse revokes once: afterwards
    /// every token of that session is refused as unknown. A locked account can still refresh.
    /// </para>
    /// <para>
    /// Rotation is transactional, and a refresh rolled back by a deadlock starts over. Detected replay revocations are committed
    /// before refusal, with concurrency handling and logging if revocation fails.
    /// </para>
    /// <para>
    /// The returned user is tracked by the scope's context, as by <see cref="IAuthUserService{TUser}.LoginAsync"/>.
    /// </para>
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Task<AuthSessionResult<TUser>> RefreshSessionAsync(
        string refreshToken,
        HttpContext httpContext,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Revokes the session associated with a refresh token.
    /// </summary>
    ///
    /// <param name="refreshToken">The refresh token; unknown tokens are ignored.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="InvalidOperationException">
    /// The scope's context has an open transaction, or an ambient transaction exists.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Revocation uses an atomic database update and preserves the previous
    /// token's replay-detection record.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Task RevokeSessionAsync(string refreshToken, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates an authenticated session and issues access and refresh tokens.
    /// </summary>
    ///
    /// <param name="user">The user receiving the session.</param>
    /// <param name="app">The application scope, or null when unscoped.</param>
    /// <param name="context">The client information recorded for the session.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>The issued tokens and their associated user.</returns>
    ///
    /// <exception cref="InvalidOperationException">
    /// The scope's context has an open transaction, or an ambient transaction exists.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// <para>
    /// Callers must validate account status and authentication requirements
    /// before creating a session. Only the refresh-token hash is stored.
    /// </para>
    /// <para>
    /// Session expiry respects both the refresh window and absolute lifetime.
    /// This method deletes the user's expired sessions and saves the new one through a context of its own, so it saves none
    /// of the scope context's pending changes and takes no part in its transaction.
    /// </para>
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Task<AuthSessionResult<TUser>> CreateSessionAsync(
        TUser user,
        string? app,
        ClientContext context,
        CancellationToken cancellationToken = default
    );
}
