using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.Auth.Credentials;

/// <summary>
/// Handles user creation, registration, and authentication.
/// </summary>
///
/// <typeparam name="TUser">The application's user entity.</typeparam>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
public interface IAuthUserService<TUser> where TUser : AuthUser
{
    /// <summary>
    /// Verifies credentials and creates a session or two-factor challenge.
    /// </summary>
    ///
    /// <param name="request">The submitted username or email and password.</param>
    /// <param name="context">The request context used for client information.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>
    /// The user and either session tokens or a two-factor challenge.
    /// Check <see cref="AuthLoginResult{TUser}.RequiresTwoFactor"/> to determine the next step.
    /// </returns>
    ///
    /// <exception cref="AlmightyShogun.AspNet.Auth.UnknownAppException">
    /// The request does not resolve to a configured application.
    /// </exception>
    /// <exception cref="InvalidCredentialsException">
    /// The identifier or password is incorrect, or the password changed during the sign-in.
    /// </exception>
    /// <exception cref="AccountLockedException">The account is locked.</exception>
    /// <exception cref="AccountDisabledException">The account is disabled.</exception>
    /// <exception cref="ConcurrentSessionUpdateException">
    /// All concurrent update retries failed.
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
    /// Unknown users receive decoy password verification. Failed password
    /// attempts count toward lockout, while successful verification may
    /// update outdated password hashes. An identifier that is one user's email and another user's username signs in
    /// the email's owner.
    /// </para>
    /// <para>
    /// Session or challenge creation is transactional and retried on a concurrency conflict, such as a deadlock; sign-ins
    /// of one user run one after the other on the user row. If it fails, the attempt is released and earlier failures
    /// are kept. Accounts requiring two-factor authentication retain their failure count until verification,
    /// but the successful password attempt itself is released. A disabled account
    /// also gets its attempt back and keeps earlier failures. A created session clears the failure count after its
    /// transaction commits. A password change or reset that commits before the session or challenge refuses the
    /// sign-in unless the submitted password also verifies against the new hash, as after a concurrent sign-in's
    /// rehash, and a rehashed password is written only while the verified hash is still stored. Every failure other
    /// than an incorrect password gives the attempt back.
    /// </para>
    /// <para>
    /// After the commit, the returned user is read by a tracking query on the scope's context, with its automatic
    /// includes; an instance that context already tracks is returned, with the stored values of every property not
    /// modified there. The sign-in writes through a context of its own, so it saves none of the scope context's pending
    /// changes.
    /// </para>
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Task<AuthLoginResult<TUser>> LoginAsync(LoginRequest request, HttpContext context, CancellationToken cancellationToken = default);

    /// <summary>
    /// Completes a two-factor challenge and creates an authenticated session.
    /// </summary>
    ///
    /// <param name="request">The challenge and submitted authentication code.</param>
    /// <param name="context">The request context used for client information.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>The issued session tokens and their associated user.</returns>
    ///
    /// <exception cref="AlmightyShogun.AspNet.Auth.UnknownAppException">
    /// The request does not resolve to a configured application.
    /// </exception>
    /// <exception cref="InvalidTwoFactorChallengeException">
    /// The challenge is invalid, expired, already used, belongs to another application, or was retired by a password
    /// change or reset or by a later sign-in.
    /// </exception>
    /// <exception cref="AccountDisabledException">The account is disabled.</exception>
    /// <exception cref="InvalidTwoFactorCodeException">
    /// The code is invalid or two-factor authentication was disabled.
    /// </exception>
    /// <exception cref="AccountLockedException">
    /// The account is locked, or the user's codes are blocked after five wrong codes in a row.
    /// </exception>
    /// <exception cref="InvalidCredentialsException">
    /// The user no longer exists, or a password change or reset committed while the completion was running.
    /// </exception>
    /// <exception cref="ConcurrentSessionUpdateException">
    /// All concurrent update retries failed.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// The scope's context has an open transaction, or an ambient transaction exists.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Challenges are single-use and application-scoped. Invalid codes leave
    /// the challenge available for retry but count toward the shared lockout
    /// limit and toward the user's limit of five wrong codes in a row, shared with
    /// <see cref="IAuthTwoFactorService{TUser}.VerifyAsync"/> and kept across sign-ins and challenges, after which every
    /// code is refused for 15 minutes; both count before the code is checked and outside the transaction. Code
    /// verification, challenge use, and session creation share one transaction, so a failed session creation leaves the
    /// code and challenge unspent.
    /// A concurrency conflict while creating or committing the session, or a deadlock while claiming the challenge or
    /// code, retries the transaction.
    /// The lockout attempt is reserved before that transaction and the failure count is cleared after it commits;
    /// if the challenge is lost to a concurrent completion, the retries run out, or sign-in fails after the code is
    /// accepted, the attempt is released and earlier failures are kept. Every failure other than
    /// <see cref="InvalidTwoFactorCodeException"/> gives the attempt and the guess back; a correct code clears both counts
    /// after the commit. The returned user is tracked, as by <see cref="LoginAsync"/>.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.1.0</since>
    Task<AuthSessionResult<TUser>> CompleteTwoFactorLoginAsync(
        CompleteTwoFactorLoginRequest request,
        HttpContext context,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Creates a user without starting an authenticated session.
    /// </summary>
    ///
    /// <param name="user">The user entity to create.</param>
    /// <param name="password">The initial password, stored as a hash.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>The created user with generated identifiers.</returns>
    ///
    /// <exception cref="UsernameTakenException">
    /// The username is already registered as a username or an email address.
    /// </exception>
    /// <exception cref="EmailTakenException">
    /// The email address is already registered as an email address or a username.
    /// </exception>
    /// <exception cref="Microsoft.EntityFrameworkCore.DbUpdateException">
    /// The database insert failed.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// The scope's context has an open transaction, or an ambient transaction exists.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Inserts <paramref name="user"/> and the new entities reachable from it through a context of its own, without a
    /// transaction; entities the scope's context tracks as stored are not inserted again, and those it tracks as added
    /// become unchanged there with their generated keys. <paramref name="user"/> is returned tracked by the scope's context,
    /// with its automatic includes loaded.
    /// Database unique indexes remain authoritative against concurrent registrations.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Task<TUser> CreateUserAsync(TUser user, string password, CancellationToken cancellationToken = default);

    /// <summary>
    /// Registers a user and creates an authenticated session.
    /// </summary>
    ///
    /// <param name="user">The user entity to register.</param>
    /// <param name="password">The initial password, stored as a hash.</param>
    /// <param name="context">The request context used for client information.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>The issued session tokens and newly registered user.</returns>
    ///
    /// <exception cref="AlmightyShogun.AspNet.Auth.UnknownAppException">
    /// The request does not resolve to a configured application.
    /// </exception>
    /// <exception cref="UsernameTakenException">
    /// The username is already registered as a username or an email address.
    /// </exception>
    /// <exception cref="EmailTakenException">
    /// The email address is already registered as an email address or a username.
    /// </exception>
    /// <exception cref="Microsoft.EntityFrameworkCore.DbUpdateException">
    /// The database insert failed.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// The scope's context has an open transaction, or an ambient transaction exists.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// User creation and session issuance occur in a single transaction on a context of the package's own; entities the
    /// scope's context tracks as stored are not inserted again, and those it tracks as added become unchanged there with
    /// their generated keys once the transaction commits. A retrying execution strategy that replays it inserts
    /// <paramref name="user"/> and the new entities reachable from it again, with new keys; a registration that fails
    /// resets their generated keys. <paramref name="user"/> is returned tracked by the scope's context, with its automatic
    /// includes loaded.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Task<AuthSessionResult<TUser>> RegisterAsync(
        TUser user,
        string password,
        HttpContext context,
        CancellationToken cancellationToken = default
    );
}
