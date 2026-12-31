namespace AlmightyShogun.AspNet.Auth.Credentials;

/// <summary>
/// Manages TOTP enrolment, verification, and recovery codes.
/// </summary>
///
/// <typeparam name="TUser">The application's user entity.</typeparam>
///
/// <remarks>
/// TOTP secrets are encrypted and recovery codes are hashed.
/// Once enrolment is confirmed, password login requires a second-factor code.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
public interface IAuthTwoFactorService<TUser> where TUser : AuthUser
{
    /// <summary>
    /// Creates a pending TOTP enrolment for an authenticator app.
    /// </summary>
    ///
    /// <param name="identifier">The user's public identifier.</param>
    /// <param name="issuer">The issuer name, overridden by <see cref="TwoFactorOptions.Issuer"/> when configured.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>The TOTP secret and authenticator URI.</returns>
    ///
    /// <exception cref="InvalidCredentialsException">The user does not exist.</exception>
    /// <exception cref="ConcurrentSessionUpdateException">
    /// Concurrent requests kept creating and deleting the enrolment through every attempt.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// The scope's context has an open transaction, or an ambient transaction exists.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// A new request replaces the previous pending secret without affecting
    /// an active enrolment. Pending secrets expire after
    /// <see cref="TwoFactorOptions.PendingSecretMinutes"/>. Concurrent first requests of one user share one enrolment,
    /// whose pending secret the last of them sets.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Task<AuthTwoFactorResult> BeginEnrolmentAsync(Guid identifier, string issuer, CancellationToken cancellationToken = default);

    /// <summary>
    /// Confirms a pending enrolment and generates recovery codes.
    /// </summary>
    ///
    /// <param name="identifier">The user's public identifier.</param>
    /// <param name="code">A valid code from the authenticator app.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>The plaintext, single-use recovery codes.</returns>
    ///
    /// <exception cref="InvalidCredentialsException">The user does not exist.</exception>
    /// <exception cref="InvalidTwoFactorCodeException">
    /// The code is invalid, the pending enrolment is missing or expired, or a concurrent completion used it first.
    /// </exception>
    /// <exception cref="ConcurrentSessionUpdateException">
    /// Every attempt at the transaction was lost to a concurrency conflict, such as a deadlock.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// The scope's context has an open transaction, or an ambient transaction exists.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Enabling two-factor authentication and replacing existing secrets and
    /// recovery codes occur in a single transaction. Only recovery-code hashes
    /// are stored.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Task<IReadOnlyList<string>> CompleteEnrolmentAsync(Guid identifier, string code, CancellationToken cancellationToken = default);

    /// <summary>
    /// Verifies a TOTP or unused recovery code during sign-in.
    /// </summary>
    ///
    /// <param name="identifier">The user's public identifier.</param>
    /// <param name="code">The submitted TOTP or recovery code.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>True if accepted; otherwise, false.</returns>
    ///
    /// <exception cref="InvalidCredentialsException">The user does not exist.</exception>
    /// <exception cref="InvalidTwoFactorCodeException">The user has no enrolment.</exception>
    /// <exception cref="AccountLockedException">
    /// The account is locked, or the user's codes are blocked after five wrong codes in a row.
    /// </exception>
    /// <exception cref="ConcurrentSessionUpdateException">
    /// Concurrent updates outlasted every retry of a reservation or of the code claim.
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
    /// Successful verification clears the shared authentication failure count and the user's wrong codes.
    /// Failed attempts count toward lockout when enabled. TOTP time steps and
    /// recovery codes are claimed atomically to prevent reuse; a claim rolled back by a deadlock is retried, and a claim
    /// that fails with an exception gives the attempt back.
    /// </para>
    /// <para>
    /// Wrong codes, TOTP and recovery alike, share one count per user with
    /// <see cref="IAuthUserService{TUser}.CompleteTwoFactorLoginAsync"/>, whether lockout is enabled or not. Five in a row
    /// refuse every code for 15 minutes without checking it; after that the count starts over.
    /// </para>
    /// <para>
    /// The attempt and the guess are reserved in their own database statements before the code is checked, through a
    /// context of the package's own, so a transaction of the scope's context neither includes nor undoes them.
    /// </para>
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Task<bool> VerifyAsync(Guid identifier, string code, CancellationToken cancellationToken = default);

    /// <summary>
    /// Disables two-factor authentication and deletes the enrolment.
    /// </summary>
    ///
    /// <param name="identifier">The user's public identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="InvalidCredentialsException">The user does not exist.</exception>
    /// <exception cref="InvalidOperationException">
    /// The scope's context has an open transaction, or an ambient transaction exists.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Deletes the secret and recovery codes. Re-enabling requires a new enrolment.
    /// Disabling an account without an enrolment has no effect.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    Task DisableAsync(Guid identifier, CancellationToken cancellationToken = default);
}
