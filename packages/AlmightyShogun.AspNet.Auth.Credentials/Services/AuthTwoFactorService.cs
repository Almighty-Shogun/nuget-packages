using OtpNet;
using System.Linq.Expressions;
using Microsoft.Extensions.Options;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.AspNetCore.DataProtection;

namespace AlmightyShogun.AspNet.Auth.Credentials;

/// <summary>
/// Manages TOTP enrolment, verification, and recovery codes.
/// </summary>
///
/// <typeparam name="TUser">The application's user entity.</typeparam>
/// <param name="contextFactory">Creates the contexts the two-factor reads and writes run on.</param>
/// <param name="credentialOptions">The two-factor authentication options.</param>
/// <param name="dataProtectionProvider">Protects stored TOTP secrets.</param>
/// <param name="lockoutGuard">Enforces the shared authentication failure limit.</param>
/// <param name="attemptGuard">Enforces the limit of wrong two-factor codes.</param>
/// <param name="transactionRunner">Runs the enrolment transactions.</param>
/// <param name="transactionGuard">Refuses a call while the caller holds an open transaction.</param>
///
/// <remarks>
/// TOTP secrets are encrypted, recovery codes are hashed, and new enrolments
/// remain pending until verified. Code verification shares the password lockout
/// budget and counts toward the user's limit of wrong codes, while enrolment operations do neither.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class AuthTwoFactorService<TUser>(
    IAuthDbContextFactory<TUser> contextFactory,
    IOptions<AuthCredentialsOptions> credentialOptions,
    IDataProtectionProvider dataProtectionProvider,
    AuthLockoutGuard<TUser> lockoutGuard,
    AuthTwoFactorAttemptGuard<TUser> attemptGuard,
    AuthTransactionRunner<TUser> transactionRunner,
    AuthCallerTransactionGuard<TUser> transactionGuard
) : IAuthTwoFactorService<TUser> where TUser : AuthUser
{
    /// <summary>
    /// The configured two-factor authentication options.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly TwoFactorOptions _options = credentialOptions.Value.TwoFactor;

    /// <summary>
    /// Protects TOTP secrets using a fixed encryption purpose.
    /// </summary>
    ///
    /// <remarks>
    /// Changing the purpose or losing protection keys makes existing secrets unreadable.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly IDataProtector _protector = dataProtectionProvider.CreateProtector("AlmightyShogun.Auth.Credentials.TwoFactor");

    /// <inheritdoc />
    public async Task<AuthTwoFactorResult> BeginEnrolmentAsync(
        Guid identifier,
        string issuer,
        CancellationToken cancellationToken = default
    )
    {
        transactionGuard.EnsureNoTransaction(nameof(BeginEnrolmentAsync));

        await using AuthDbContext<TUser> database = contextFactory.Create();

        TUser user = await GetUserAsync(database, candidate => candidate.Identifier == identifier, cancellationToken);

        byte[] secret = RandomNumberGenerator.GetBytes(20);

        var base32Secret = Base32Encoding.ToString(secret);

        await SavePendingSecretAsync(
            database,
            user.Id,
            _protector.Protect(base32Secret),
            DateTimeOffset.UtcNow.AddMinutes(_options.PendingSecretMinutes),
            cancellationToken
        );

        string label = string.IsNullOrWhiteSpace(_options.Issuer) ? issuer : _options.Issuer;

        string uri = $"otpauth://totp/{Uri.EscapeDataString(label)}:{Uri.EscapeDataString(user.Email)}"
                     + $"?secret={base32Secret}&issuer={Uri.EscapeDataString(label)}"
                     + $"&digits={_options.Digits}&period={_options.PeriodSeconds}";

        return new AuthTwoFactorResult
        {
            Secret = base32Secret,
            Uri = uri
        };
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> CompleteEnrolmentAsync(
        Guid identifier,
        string code,
        CancellationToken cancellationToken = default
    )
    {
        transactionGuard.EnsureNoTransaction(nameof(CompleteEnrolmentAsync));

        return await transactionRunner.CommitWithRetryAsync<IReadOnlyList<string>>(async database =>
        {
            UserTwoFactor enrolment = await GetEnrolmentAsync(database, identifier, cancellationToken);

            if (enrolment.PendingSecret is null || enrolment.PendingSecretExpiresAt is not { } expiresAt ||
                expiresAt <= DateTimeOffset.UtcNow)
                throw new InvalidTwoFactorCodeException();

            string pendingSecret = enrolment.PendingSecret;

            if (!TryVerifyTotp(pendingSecret, code, out long window))
                throw new InvalidTwoFactorCodeException();

            // Takes the enrolment row before the codes, and only while the verified pending secret is still stored, so
            // concurrent completions run one after the other and only the first one enables it.
            int completed = await database.UserTwoFactors
                .Where(twoFactor => twoFactor.Id == enrolment.Id && twoFactor.PendingSecret == pendingSecret)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(twoFactor => twoFactor.Secret, pendingSecret)
                        .SetProperty(twoFactor => twoFactor.PendingSecret, (string?)null)
                        .SetProperty(twoFactor => twoFactor.PendingSecretExpiresAt, (DateTimeOffset?)null)
                        .SetProperty(twoFactor => twoFactor.LastWindow, window)
                        .SetProperty(twoFactor => twoFactor.IsEnabled, true),
                    cancellationToken
                );

            if (completed is not 1)
                throw new InvalidTwoFactorCodeException();

            await database.TwoFactorRecoveryCodes
                .Where(recoveryCode => recoveryCode.UserTwoFactorId == enrolment.Id)
                .ExecuteDeleteAsync(cancellationToken);

            List<string> recoveryCodes = [];
            List<TwoFactorRecoveryCode> rows = [];

            for (var index = 0; index < _options.RecoveryCodeCount; index++)
            {
                string recoveryCode = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(12));

                recoveryCodes.Add(recoveryCode);
                rows.Add(new TwoFactorRecoveryCode { UserTwoFactorId = enrolment.Id, CodeHash = TokenHasher.Hash(recoveryCode) });
            }

            database.TwoFactorRecoveryCodes.AddRange(rows);

            await database.SaveChangesAsync(cancellationToken);

            return recoveryCodes;
        }, null, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<bool> VerifyAsync(Guid identifier, string code, CancellationToken cancellationToken = default)
    {
        transactionGuard.EnsureNoTransaction(nameof(VerifyAsync));

        await using AuthDbContext<TUser> database = contextFactory.Create();

        return await VerifyCodeAsync(database, identifier, code, true, cancellationToken);
    }

    /// <inheritdoc />
    public async Task DisableAsync(Guid identifier, CancellationToken cancellationToken = default)
    {
        transactionGuard.EnsureNoTransaction(nameof(DisableAsync));

        TUser user;

        await using (AuthDbContext<TUser> database = contextFactory.Create())
        {
            user = await GetUserAsync(database, candidate => candidate.Identifier == identifier, cancellationToken);
        }

        // Bulk deletes, so a concurrent disable that removed the rows first is no failure.
        await transactionRunner.CommitAsync(async database =>
        {
            await database.TwoFactorRecoveryCodes
                .Where(recoveryCode => database.UserTwoFactors
                    .Any(twoFactor => twoFactor.Id == recoveryCode.UserTwoFactorId && twoFactor.UserId == user.Id))
                .ExecuteDeleteAsync(cancellationToken);

            return await database.UserTwoFactors
                .Where(twoFactor => twoFactor.UserId == user.Id)
                .ExecuteDeleteAsync(cancellationToken);
        }, null, cancellationToken);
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
    /// Retrieves a user's two-factor enrolment without tracking.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="identifier">The user's public identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>The enrolment, without its recovery codes.</returns>
    ///
    /// <exception cref="InvalidCredentialsException">The user does not exist.</exception>
    /// <exception cref="InvalidTwoFactorCodeException">No enrolment exists.</exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Every write to the enrolment is a bulk update, which would leave a tracked enrolment stale.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static async Task<UserTwoFactor> GetEnrolmentAsync(
        AuthDbContext<TUser> database,
        Guid identifier,
        CancellationToken cancellationToken
    )
    {
        TUser user = await GetUserAsync(database, candidate => candidate.Identifier == identifier, cancellationToken);

        UserTwoFactor? twoFactor = await database.UserTwoFactors
            .AsNoTracking()
            .FirstOrDefaultAsync(twoFactor => twoFactor.UserId == user.Id, cancellationToken);

        return twoFactor ?? throw new InvalidTwoFactorCodeException();
    }

    /// <summary>
    /// Stores a pending secret on the user's enrolment, creating a disabled enrolment when the user has none.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="userId">The user's database identifier.</param>
    /// <param name="pendingSecret">The protected pending secret.</param>
    /// <param name="expiresAt">The pending secret's expiration timestamp.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="ConcurrentSessionUpdateException">
    /// The enrolment kept being created and removed concurrently through every attempt.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// A failed insert while another enrolment of the user now exists counts as a concurrent first enrolment, and the
    /// next attempt updates that row; with no row, the insert failure is rethrown.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private async Task SavePendingSecretAsync(
        AuthDbContext<TUser> database,
        int userId,
        string pendingSecret,
        DateTimeOffset expiresAt,
        CancellationToken cancellationToken
    )
    {
        for (var attempt = 1;; attempt++)
        {
            int updated = await database.UserTwoFactors
                .Where(twoFactor => twoFactor.UserId == userId)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(twoFactor => twoFactor.PendingSecret, pendingSecret)
                        .SetProperty(twoFactor => twoFactor.PendingSecretExpiresAt, expiresAt),
                    cancellationToken
                );

            if (updated is 1) return;

            UserTwoFactor enrolment = new()
            {
                UserId = userId,
                PendingSecret = pendingSecret,
                PendingSecretExpiresAt = expiresAt
            };

            try
            {
                // Inserts on a context of its own, so a failed insert stays out of the next one.
                await using AuthDbContext<TUser> insertContext = contextFactory.Create();

                insertContext.UserTwoFactors.Add(enrolment);

                await insertContext.SaveChangesAsync(cancellationToken);

                return;
            }
            catch (DbUpdateException exception)
            {
                bool existingEnrolment = await database.UserTwoFactors
                    .AsNoTracking()
                    .AnyAsync(twoFactor => twoFactor.UserId == userId, cancellationToken);

                if (!existingEnrolment) throw;

                if (attempt >= AuthSessionDefaults.CredentialWriteAttempts)
                    throw new ConcurrentSessionUpdateException(exception);
            }
        }
    }

    /// <summary>
    /// Verifies a TOTP or unused recovery code and claims it against reuse.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="identifier">The user's public identifier.</param>
    /// <param name="code">The submitted TOTP or recovery code.</param>
    /// <param name="settleAttempts">Whether to reserve a lockout attempt and a guess first, and settle both afterwards.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>True if accepted; otherwise, false.</returns>
    ///
    /// <exception cref="InvalidCredentialsException">The user does not exist.</exception>
    /// <exception cref="InvalidTwoFactorCodeException">The user has no enrolment.</exception>
    /// <exception cref="AccountLockedException">
    /// <paramref name="settleAttempts"/> is <c>true</c> and the account is locked or the user's codes are blocked.
    /// </exception>
    /// <exception cref="ConcurrentSessionUpdateException">
    /// <paramref name="settleAttempts"/> is <c>true</c> and a reservation or every attempt at the claim was lost to
    /// concurrent updates.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// With <paramref name="settleAttempts"/> set this runs outside a transaction, so a claim lost to a deadlock is retried
    /// here, and the attempt and guess are given back when the claim fails with any exception; otherwise the deadlock
    /// propagates to the caller's transaction retry. A wrong code keeps both, and an accepted one clears both; a failed
    /// clear leaves the failures counted and still returns <c>true</c>.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private async Task<bool> VerifyCodeAsync(
        AuthDbContext<TUser> database,
        Guid identifier,
        string code,
        bool settleAttempts,
        CancellationToken cancellationToken
    )
    {
        UserTwoFactor enrolment = await GetEnrolmentAsync(database, identifier, cancellationToken);

        if (!IsVerifiable(enrolment))
            return false;

        if (!settleAttempts)
            return await ClaimCodeAsync(database, enrolment, code, cancellationToken);

        await ReserveAttemptsAsync(enrolment.UserId, cancellationToken);

        var accepted = false;

        try
        {
            await ConflictRetry.RunAsync(async () =>
            {
                accepted = await ClaimCodeAsync(database, enrolment, code, cancellationToken);

                return true;
            });
        }
        catch (Exception)
        {
            await ReleaseVerificationAttemptAsync(enrolment.UserId);

            throw;
        }

        if (accepted)
        {
            await ClearVerificationAttemptsAsync(enrolment.UserId);
        }
        else
        {
            await RejectVerificationAttemptAsync(enrolment.UserId);
        }

        return accepted;
    }

    /// <summary>
    /// Checks a TOTP or recovery code and claims the matching time step or recovery code against reuse.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="enrolment">The verifiable two-factor enrolment.</param>
    /// <param name="code">The submitted TOTP or recovery code.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>True if the code matched and this call claimed it; otherwise, false.</returns>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// A provider write conflict on the claim counts as a concurrent request having claimed it first. A deadlock
    /// propagates, since it rolled the claim back without anything being claimed.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private async Task<bool> ClaimCodeAsync(
        AuthDbContext<TUser> database,
        UserTwoFactor enrolment,
        string code,
        CancellationToken cancellationToken
    )
    {
        if (TryVerifyTotp(enrolment.Secret!, code, out long window))
        {
            int affected;

            try
            {
                affected = await database.UserTwoFactors
                    .Where(twoFactor => twoFactor.Id == enrolment.Id && (twoFactor.LastWindow == null || twoFactor.LastWindow < window))
                    .ExecuteUpdateAsync(setters => setters.SetProperty(twoFactor => twoFactor.LastWindow, window), cancellationToken);
            }
            catch (Exception exception) when (ConcurrencyConflict.IsConflict(exception) && !ConcurrencyConflict.IsDeadlock(exception))
            {
                // A write conflict means a concurrent request claimed the time step first, such as MariaDB error 1020.
                return false;
            }

            return affected is 1;
        }

        string codeHash = TokenHasher.Hash(code);

        DateTimeOffset now = DateTimeOffset.UtcNow;

        int recoveryCodeAffected;

        try
        {
            recoveryCodeAffected = await database.TwoFactorRecoveryCodes
                .Where(recoveryCode => recoveryCode.UserTwoFactorId == enrolment.Id)
                .Where(recoveryCode => recoveryCode.CodeHash == codeHash && recoveryCode.UsedAt == null)
                .ExecuteUpdateAsync(setters => setters.SetProperty(recoveryCode => recoveryCode.UsedAt, now), cancellationToken);
        }
        catch (Exception exception) when (ConcurrencyConflict.IsConflict(exception) && !ConcurrencyConflict.IsDeadlock(exception))
        {
            // A write conflict means a concurrent request claimed the recovery code first.
            return false;
        }

        return recoveryCodeAffected is 1;
    }

    /// <summary>
    /// Determines whether an enrolment can verify sign-in codes.
    /// </summary>
    ///
    /// <param name="enrolment">The two-factor enrolment.</param>
    ///
    /// <returns>True if the enrolment is enabled and has a secret; otherwise, false.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool IsVerifiable(UserTwoFactor enrolment)
        => enrolment.IsEnabled && !string.IsNullOrWhiteSpace(enrolment.Secret);

    /// <summary>
    /// Verifies a TOTP code against a protected secret.
    /// </summary>
    ///
    /// <param name="protectedSecret">The encrypted TOTP secret.</param>
    /// <param name="code">The submitted authentication code.</param>
    /// <param name="window">The matching time window, or zero if none.</param>
    ///
    /// <returns>True if the code is valid; otherwise, false.</returns>
    ///
    /// <remarks>
    /// Accepts the configured adjacent time windows. Invalid protection data
    /// returns false; replay prevention is handled by the caller.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private bool TryVerifyTotp(string protectedSecret, string code, out long window)
    {
        window = 0;

        if (string.IsNullOrWhiteSpace(protectedSecret))
            return false;

        byte[] secret;

        try
        {
            secret = Base32Encoding.ToBytes(_protector.Unprotect(protectedSecret));
        }
        catch (CryptographicException)
        {
            return false;
        }

        Totp totp = new(secret, _options.PeriodSeconds, totpSize: _options.Digits);

        return totp.VerifyTotp(code, out window, VerificationWindow.RfcSpecifiedNetworkDelay);
    }

    /// <summary>
    /// Reserves a guess and a lockout attempt for a code that is checked next.
    /// </summary>
    ///
    /// <param name="userId">The user's database identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="AccountLockedException">
    /// The user's codes are blocked or the account is locked.
    /// </exception>
    /// <exception cref="InvalidTwoFactorCodeException">
    /// The user has no enrolment.
    /// </exception>
    /// <exception cref="ConcurrentSessionUpdateException">
    /// Concurrent changes outlasted every reservation round.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// A failed lockout reservation gives the guess back. Must run outside a transaction.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private async Task ReserveAttemptsAsync(int userId, CancellationToken cancellationToken)
    {
        // Reserves the guess first, so a blocked code leaves the account lockout untouched.
        await attemptGuard.ReserveAttemptAsync(userId, cancellationToken);

        try
        {
            await lockoutGuard.ReserveAttemptAsync(userId, cancellationToken);
        }
        catch (Exception)
        {
            try
            {
                await attemptGuard.ReleaseAttemptAsync(userId, CancellationToken.None);
            }
            catch (Exception)
            {
                // Keeps the lockout's failure as the outcome; a failed release only leaves the guess counted.
            }

            throw;
        }
    }

    /// <summary>
    /// Reserves a lockout attempt and a guess for a sign-in code that is checked later.
    /// </summary>
    ///
    /// <param name="identifier">The user's public identifier.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>True if both were reserved; false if the enrolment is disabled or has no secret.</returns>
    ///
    /// <exception cref="InvalidCredentialsException">The user does not exist.</exception>
    /// <exception cref="InvalidTwoFactorCodeException">The user has no enrolment.</exception>
    /// <exception cref="AccountLockedException">The account is locked or the user's codes are blocked.</exception>
    /// <exception cref="ConcurrentSessionUpdateException">
    /// Concurrent changes to the lockout record or the enrolment outlasted every reservation round.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Must run outside a transaction; the caller checks the code with <see cref="VerifyReservedAsync"/> and settles both with
    /// <see cref="RejectVerificationAttemptAsync"/>, <see cref="ReleaseVerificationAttemptAsync"/> or
    /// <see cref="ClearVerificationAttemptsAsync"/>.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    internal async Task<bool> ReserveVerificationAttemptAsync(Guid identifier, CancellationToken cancellationToken)
    {
        UserTwoFactor enrolment;

        await using (AuthDbContext<TUser> database = contextFactory.Create())
        {
            enrolment = await GetEnrolmentAsync(database, identifier, cancellationToken);
        }

        if (!IsVerifiable(enrolment))
            return false;

        await ReserveAttemptsAsync(enrolment.UserId, cancellationToken);

        return true;
    }

    /// <summary>
    /// Verifies a TOTP or unused recovery code against an attempt and a guess the caller already reserved.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="identifier">The user's public identifier.</param>
    /// <param name="code">The submitted TOTP or recovery code.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>True if accepted; otherwise, false.</returns>
    ///
    /// <exception cref="InvalidCredentialsException">The user does not exist.</exception>
    /// <exception cref="InvalidTwoFactorCodeException">The user has no enrolment.</exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Neither reserves nor settles a lockout attempt or a guess, so it can run inside the caller's transaction.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    internal async Task<bool> VerifyReservedAsync(
        AuthDbContext<TUser> database,
        Guid identifier,
        string code,
        CancellationToken cancellationToken
    ) => await VerifyCodeAsync(database, identifier, code, false, cancellationToken);

    /// <summary>
    /// Settles a rejected code without letting a failure replace the caller's outcome.
    /// </summary>
    ///
    /// <param name="userId">The user's database identifier.</param>
    ///
    /// <remarks>
    /// Keeps the reserved guess and lockout attempt, and starts the block when every guess is taken.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    internal async Task RejectVerificationAttemptAsync(int userId)
    {
        try
        {
            await attemptGuard.RejectAttemptAsync(userId, CancellationToken.None);
        }
        catch (Exception)
        {
            // Keeps the rejection as the outcome; the next reservation blocks a run whose every guess is taken.
        }
    }

    /// <summary>
    /// Gives back the reserved guess and lockout attempt without letting a failed release replace the caller's outcome.
    /// </summary>
    ///
    /// <param name="userId">The user's database identifier.</param>
    ///
    /// <remarks>
    /// Callers must invoke this at most once per reservation.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    internal async Task ReleaseVerificationAttemptAsync(int userId)
    {
        try
        {
            await attemptGuard.ReleaseAttemptAsync(userId, CancellationToken.None);
        }
        catch (Exception)
        {
            // Keeps the caller's outcome; a failed release only leaves the guess counted.
        }

        try
        {
            await lockoutGuard.ReleaseAttemptAsync(userId, CancellationToken.None);
        }
        catch (Exception)
        {
            // Keeps the caller's outcome; a failed release only leaves the attempt counted.
        }
    }

    /// <summary>
    /// Clears the user's wrong codes and lockout failures without letting a failed clear replace the caller's outcome.
    /// </summary>
    ///
    /// <param name="userId">The user's database identifier.</param>
    ///
    /// <remarks>
    /// Called after a code is accepted, once its unit has committed.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    internal async Task ClearVerificationAttemptsAsync(int userId)
    {
        try
        {
            await attemptGuard.ClearAttemptsAsync(userId, CancellationToken.None);
        }
        catch (Exception)
        {
            // The code is spent; a failed clear only leaves the wrong codes counted until the next success.
        }

        try
        {
            await lockoutGuard.ClearLockoutAsync(userId, CancellationToken.None);
        }
        catch (Exception)
        {
            // The code is spent; a failed clear only leaves the failures counted until the next success.
        }
    }
}
