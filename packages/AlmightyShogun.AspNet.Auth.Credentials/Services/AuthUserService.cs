using System.Data.Common;
using Microsoft.AspNetCore.Http;
using AlmightyShogun.AspNet.Core;
using Microsoft.Extensions.Options;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace AlmightyShogun.AspNet.Auth.Credentials;

/// <summary>
/// Handles user registration, password login, and two-factor sign-in.
/// </summary>
///
/// <typeparam name="TUser">The application's user entity.</typeparam>
/// <param name="contextFactory">Creates the contexts the sign-in reads and writes run on.</param>
/// <param name="credentialOptions">The credential and two-factor options.</param>
/// <param name="appHostResolver">Resolves the application associated with the request.</param>
/// <param name="lockoutGuard">Enforces the authentication failure limit.</param>
/// <param name="sessionService">Creates authenticated sessions.</param>
/// <param name="twoFactorService">Verifies two-factor authentication codes.</param>
/// <param name="transactionRunner">Runs the sign-in and registration transactions.</param>
/// <param name="userTracker">Tracks the users that sign-ins and registrations return.</param>
/// <param name="transactionGuard">Refuses a call while the caller holds an open transaction.</param>
///
/// <remarks>
/// Unknown users receive decoy password verification. Valid passwords create
/// sessions directly unless two-factor authentication is enabled, in which
/// case a challenge must be completed first; wrong codes count toward the user's limit in
/// <see cref="AuthTwoFactorAttemptGuard{TUser}"/>.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>4.0.0</since>
internal sealed class AuthUserService<TUser>(
    IAuthDbContextFactory<TUser> contextFactory,
    IOptions<AuthCredentialsOptions> credentialOptions,
    IAppHostResolver appHostResolver,
    AuthLockoutGuard<TUser> lockoutGuard,
    AuthSessionService<TUser> sessionService,
    AuthTwoFactorService<TUser> twoFactorService,
    AuthTransactionRunner<TUser> transactionRunner,
    AuthUserTracker<TUser> userTracker,
    AuthCallerTransactionGuard<TUser> transactionGuard
) : IAuthUserService<TUser> where TUser : AuthUser
{
    /// <summary>
    /// The password hasher used for hashing and verification.
    /// </summary>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private readonly PasswordHasher<TUser> _hasher = new();

    /// <inheritdoc />
    public async Task<AuthLoginResult<TUser>> LoginAsync(
        LoginRequest request,
        HttpContext context,
        CancellationToken cancellationToken = default
    )
    {
        transactionGuard.EnsureNoTransaction(nameof(LoginAsync));

        string? app = appHostResolver.Resolve();

        ClientContext clientContext = context.GetClientContext();

        TUser? user;

        await using (AuthDbContext<TUser> database = contextFactory.Create())
        {
            // An identifier can match one user's email and another user's username, as after concurrent registrations;
            // the email owner wins, so the result never depends on the database's row order.
            user = await database.Users.AsNoTracking()
                .Where(candidate => candidate.Username == request.Identifier || candidate.Email == request.Identifier)
                .OrderBy(candidate => candidate.Email == request.Identifier ? 0 : 1)
                .ThenBy(candidate => candidate.Id)
                .FirstOrDefaultAsync(cancellationToken);
        }

        if (user is null)
        {
            VerifyDecoy(request.Password);

            throw new InvalidCredentialsException();
        }

        await lockoutGuard.ReserveAttemptAsync(user.Id, cancellationToken);

        // Set once the attempt must stay counted or was already released, so the catch releases it at most once.
        var attemptSettled = false;

        AuthSessionResult<TUser> session;

        try
        {
            PasswordVerificationResult verification = _hasher.VerifyHashedPassword(user, user.Password, request.Password);

            if (verification is PasswordVerificationResult.Failed)
            {
                attemptSettled = true;

                throw new InvalidCredentialsException();
            }

            if (!user.IsActive)
                throw new AccountDisabledException();

            bool enrolled;

            await using (AuthDbContext<TUser> database = contextFactory.Create())
            {
                enrolled = await database.UserTwoFactors
                    .AnyAsync(enrolment => enrolment.UserId == user.Id && enrolment.IsEnabled, cancellationToken);
            }

            if (enrolled)
            {
                // Marks the attempt released before the release runs, so a release that fails partway never runs twice.
                attemptSettled = true;

                await ReleaseAttemptSafelyAsync(user.Id);
            }

            string verifiedPasswordHash = user.Password;

            string passwordHash = verification is PasswordVerificationResult.SuccessRehashNeeded
                ? _hasher.HashPassword(user, request.Password)
                : verifiedPasswordHash;

            // The hash the committed attempt's guard left stored, which a concurrent sign-in's rehash can have replaced.
            string storedPasswordHash = passwordHash;

            if (enrolled)
            {
                string challenge = await transactionRunner.CommitWithRetryAsync(async database =>
                {
                    storedPasswordHash = await GuardPasswordAsync(
                        database,
                        user,
                        verifiedPasswordHash,
                        passwordHash,
                        request.Password,
                        cancellationToken
                    );

                    return await IssueChallengeAsync(database, user.Id, app, clientContext, cancellationToken);
                }, null, cancellationToken);

                user.Password = storedPasswordHash;

                return new AuthLoginResult<TUser> { User = await userTracker.TrackAsync(user, cancellationToken), Challenge = challenge };
            }

            session = await transactionRunner.CommitWithRetryAsync(async database =>
            {
                storedPasswordHash = await GuardPasswordAsync(
                    database,
                    user,
                    verifiedPasswordHash,
                    passwordHash,
                    request.Password,
                    cancellationToken
                );

                return await sessionService.CreateSessionAsync(database, user, app, clientContext, cancellationToken);
            }, null, cancellationToken);

            user.Password = storedPasswordHash;
        }
        catch
        {
            if (!attemptSettled)
            {
                await ReleaseAttemptSafelyAsync(user.Id);
            }

            throw;
        }

        try
        {
            // Clears after commit, as CompleteTwoFactorLoginAsync does; inside the transaction the delete can conflict
            // with concurrent attempts under snapshot isolation, such as MariaDB error 1020.
            await lockoutGuard.ClearLockoutAsync(user.Id, CancellationToken.None);
        }
        catch (Exception)
        {
            // The session is committed; a failed clear only leaves the failures counted until the next success.
        }

        AuthSessionResult<TUser> tracked = await userTracker.TrackAsync(session, cancellationToken);

        return new AuthLoginResult<TUser> { User = tracked.User, Session = tracked };
    }

    /// <inheritdoc />
    public async Task<AuthSessionResult<TUser>> CompleteTwoFactorLoginAsync(
        CompleteTwoFactorLoginRequest request,
        HttpContext context,
        CancellationToken cancellationToken = default
    )
    {
        transactionGuard.EnsureNoTransaction(nameof(CompleteTwoFactorLoginAsync));

        string? app = appHostResolver.Resolve();

        ClientContext clientContext = context.GetClientContext();

        DateTimeOffset now = DateTimeOffset.UtcNow;

        string challengeHash = TokenHasher.Hash(request.Challenge);

        TwoFactorChallenge? pending;
        TUser? user;

        await using (AuthDbContext<TUser> database = contextFactory.Create())
        {
            pending = await database.TwoFactorChallenges.AsNoTracking()
                .Where(candidate => candidate.TokenHash == challengeHash)
                .Where(candidate => candidate.UsedAt == null && candidate.ExpiresAt > now)
                .FirstOrDefaultAsync(cancellationToken);

            if (pending is null || pending.App != app)
                throw new InvalidTwoFactorChallengeException();

            user = await database.Users.AsNoTracking()
                .FirstOrDefaultAsync(candidate => candidate.Id == pending.UserId, cancellationToken);
        }

        if (user is null)
            throw new InvalidCredentialsException();

        if (!user.IsActive)
            throw new AccountDisabledException();

        if (!await twoFactorService.ReserveVerificationAttemptAsync(user.Identifier, cancellationToken))
            throw new InvalidTwoFactorCodeException();

        string verifiedPasswordHash = user.Password;
        AuthSessionResult<TUser> result;

        try
        {
            result = await transactionRunner.CommitWithRetryAsync(async database =>
            {
                // Takes the user row first, in the order password changes take it. A password change or reset retires
                // every challenge, so a still unused challenge was issued under this hash.
                await GuardPasswordAsync(database, user, verifiedPasswordHash, verifiedPasswordHash, null, cancellationToken);

                // Spends the challenge before the code is checked, so every loser of a concurrent completion of one
                // challenge fails with InvalidTwoFactorChallengeException first; a rejected code rolls it back.
                await SpendChallengeAsync(database, pending.Id, DateTimeOffset.UtcNow, cancellationToken);

                if (!await twoFactorService.VerifyReservedAsync(database, user.Identifier, request.Code, cancellationToken))
                    throw new InvalidTwoFactorCodeException();

                return await sessionService.CreateSessionAsync(database, user, pending.App, clientContext, cancellationToken);
            }, null, cancellationToken);
        }
        catch (InvalidTwoFactorCodeException)
        {
            // A rejected code or a removed enrolment keeps the attempt and the guess.
            await twoFactorService.RejectVerificationAttemptAsync(user.Id);

            throw;
        }
        catch (Exception)
        {
            await twoFactorService.ReleaseVerificationAttemptAsync(user.Id);

            throw;
        }

        // Clears after commit; inside the transaction the delete can conflict with concurrent attempts under snapshot
        // isolation, such as MariaDB error 1020.
        await twoFactorService.ClearVerificationAttemptsAsync(user.Id);

        return await userTracker.TrackAsync(result, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<TUser> CreateUserAsync(TUser user, string password, CancellationToken cancellationToken = default)
    {
        transactionGuard.EnsureNoTransaction(nameof(CreateUserAsync));

        Dictionary<object, PropertyValues> inserted;

        await using (AuthDbContext<TUser> database = contextFactory.Create())
        {
            await EnsureCredentialsAvailableAsync(database, user.Username, user.Email, cancellationToken);

            user.Password = _hasher.HashPassword(user, password);

            List<EntityEntry> added = TrackNewUser(database, user);

            try
            {
                await database.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (UniqueViolation.Find(exception) is { } violation)
            {
                await ThrowIfCredentialTakenAsync(violation, user.Username, user.Email, cancellationToken);

                throw;
            }

            inserted = ReadInserted(added);
        }

        await userTracker.TrackInsertedAsync(user, inserted, cancellationToken);

        return user;
    }

    /// <inheritdoc />
    public async Task<AuthSessionResult<TUser>> RegisterAsync(
        TUser user,
        string password,
        HttpContext context,
        CancellationToken cancellationToken = default
    )
    {
        transactionGuard.EnsureNoTransaction(nameof(RegisterAsync));

        string? app = appHostResolver.Resolve();
        ClientContext clientContext = context.GetClientContext();

        user.Password = _hasher.HashPassword(user, password);

        Dictionary<object, PropertyValues> inserted = [];
        AuthSessionResult<TUser> result;

        try
        {
            result = await transactionRunner.RunAsync(async database =>
            {
                List<EntityEntry> added = TrackNewUser(database, user);

                List<PropertyEntry> generatedValues =
                [
                    .. added
                        .SelectMany(entry => entry.Properties)
                        .Where(property => property.IsTemporary)
                ];

                try
                {
                    await using IDbContextTransaction transaction = await database.Database.BeginTransactionAsync(cancellationToken);

                    await EnsureCredentialsAvailableAsync(database, user.Username, user.Email, cancellationToken);
                    await database.SaveChangesAsync(cancellationToken);

                    inserted = ReadInserted(added);

                    // Detaches the saved user, so the new session stays out of its sessions.
                    DetachAll(database);

                    AuthSessionResult<TUser> session = await sessionService.CreateSessionAsync(
                        database,
                        user,
                        app,
                        clientContext,
                        cancellationToken
                    );

                    await transaction.CommitAsync(cancellationToken);

                    return session;
                }
                catch
                {
                    // A rolled-back insert leaves its keys on the caller's entities, so a replay or a new call inserts them again.
                    DetachAll(database);

                    foreach (PropertyEntry property in generatedValues)
                    {
                        property.CurrentValue = property.Metadata.Sentinel;
                    }

                    throw;
                }
            }, cancellationToken);
        }
        catch (DbUpdateException exception) when (UniqueViolation.Find(exception) is { } violation)
        {
            await ThrowIfCredentialTakenAsync(violation, user.Username, user.Email, cancellationToken);

            throw;
        }

        await userTracker.TrackInsertedAsync(user, inserted, cancellationToken);

        return result;
    }

    /// <summary>
    /// Performs decoy password verification for an unknown user.
    /// </summary>
    ///
    /// <param name="password">The submitted password.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static void VerifyDecoy(string password) => AuthTimingDefence.SpendVerification(password);

    /// <summary>
    /// Releases a reserved authentication attempt without letting a failed release replace the caller's outcome.
    /// </summary>
    ///
    /// <param name="userId">The user's database identifier.</param>
    ///
    /// <remarks>
    /// A failed release only leaves the attempt counted; callers must invoke this at most once per reservation.
    /// </remarks>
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

    /// <summary>
    /// Confirms inside the sign-in transaction that the password is still the verified one, and writes its rehash.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="user">The signing-in user.</param>
    /// <param name="verifiedPasswordHash">The password hash the sign-in verified.</param>
    /// <param name="passwordHash">The hash to store: the rehash, or the verified hash when none is needed.</param>
    /// <param name="password">The submitted password, or <c>null</c> to refuse any changed hash without verifying it.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>The hash stored once the guard holds.</returns>
    ///
    /// <exception cref="InvalidCredentialsException">
    /// The password changed since it was verified.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// The guarded update locks the user row until the sign-in commits, so it and a password change or reset run one
    /// after the other: a change that commits first refuses the sign-in, and a later one revokes the new session.
    /// A changed hash that <paramref name="password"/> still verifies, such as a concurrent sign-in's rehash, is guarded
    /// once more without a rehash. Running it in each attempt keeps the rehash through a commit retry.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private async Task<string> GuardPasswordAsync(
        AuthDbContext<TUser> database,
        TUser user,
        string verifiedPasswordHash,
        string passwordHash,
        string? password,
        CancellationToken cancellationToken
    )
    {
        int affectedRows = await database.Users
            .Where(candidate => candidate.Id == user.Id && candidate.Password == verifiedPasswordHash)
            .ExecuteUpdateAsync(setters => setters.SetProperty(candidate => candidate.Password, passwordHash), cancellationToken);

        if (affectedRows is 1)
            return passwordHash;

        // A provider that counts only changed rows, such as MySQL with UseAffectedRows, reports 0 for an unchanged hash
        // although the update matched and locked the row.
        bool unchanged = passwordHash == verifiedPasswordHash && await database.Users
            .AnyAsync(candidate => candidate.Id == user.Id && candidate.Password == verifiedPasswordHash, cancellationToken);

        if (unchanged)
            return passwordHash;

        if (password is null)
            throw new InvalidCredentialsException();

        string? storedPasswordHash = await database.Users
            .Where(candidate => candidate.Id == user.Id)
            .Select(candidate => candidate.Password)
            .FirstOrDefaultAsync(cancellationToken);

        // A concurrent sign-in with the same password can have committed its rehash since this one read the hash. Guards
        // once more on the stored hash, without a rehash or a further check, so a hash that changes again still refuses.
        bool rehashedConcurrently = storedPasswordHash is not null
                                    && storedPasswordHash != verifiedPasswordHash
                                    && _hasher.VerifyHashedPassword(user, storedPasswordHash, password) is not
                                        PasswordVerificationResult.Failed;

        if (rehashedConcurrently)
            return await GuardPasswordAsync(database, user, storedPasswordHash!, storedPasswordHash!, null, cancellationToken);

        throw new InvalidCredentialsException();
    }

    /// <summary>
    /// Issues a two-factor challenge and retires previous challenges.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="userId">The user's database identifier.</param>
    /// <param name="app">The application associated with the sign-in.</param>
    /// <param name="context">The client context used for auditing.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>The plaintext challenge; only its hash is stored.</returns>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Expired challenges are removed within the caller's transaction. Sign-ins of one user serialize on the user row,
    /// so only the latest challenge stays active.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.1.0</since>
    private async Task<string> IssueChallengeAsync(
        AuthDbContext<TUser> database,
        int userId,
        string? app,
        ClientContext context,
        CancellationToken cancellationToken
    )
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;

        await RetireActiveChallengesAsync(database, userId, now, cancellationToken);

        await database.TwoFactorChallenges
            .Where(candidate => candidate.UserId == userId && candidate.ExpiresAt <= now)
            .ExecuteDeleteAsync(cancellationToken);

        string challenge = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(48));

        TwoFactorChallenge row = new()
        {
            App = app,
            UserId = userId,
            CreatedAt = now,
            ExpiresAt = now.AddMinutes(credentialOptions.Value.TwoFactor.ChallengeMinutes),
            TokenHash = TokenHasher.Hash(challenge),
            RequestedIpAddress = ColumnValue.Truncate(context.IpAddress, 45)
        };

        database.TwoFactorChallenges.Add(row);

        await database.SaveChangesAsync(cancellationToken);

        return challenge;
    }

    /// <summary>
    /// Marks the user's outstanding two-factor challenges as used.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="userId">The user's database identifier.</param>
    /// <param name="now">The timestamp assigned to retired challenges.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Uses a direct database update within the caller's transaction.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.1.0</since>
    private static async Task RetireActiveChallengesAsync(
        AuthDbContext<TUser> database,
        int userId,
        DateTimeOffset now,
        CancellationToken cancellationToken
    ) => await database.TwoFactorChallenges
        .Where(challenge => challenge.UserId == userId && challenge.UsedAt == null)
        .ExecuteUpdateAsync(setters => setters.SetProperty(challenge => challenge.UsedAt, now), cancellationToken);

    /// <summary>
    /// Atomically redeems an unused, unexpired two-factor challenge.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="challengeId">The challenge's database identifier.</param>
    /// <param name="now">The redemption timestamp.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="InvalidTwoFactorChallengeException">
    /// The challenge expired or was already used or retired.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// The guarded update prevents concurrent redemption of the same challenge; a provider write conflict on it, such as
    /// MariaDB error 1020, counts as the challenge already being used. A deadlock propagates, since it rolled the
    /// caller's transaction back without spending the challenge.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.1.0</since>
    private static async Task SpendChallengeAsync(
        AuthDbContext<TUser> database,
        int challengeId,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        int affectedRows;

        try
        {
            affectedRows = await database.TwoFactorChallenges
                .Where(challenge => challenge.Id == challengeId && challenge.UsedAt == null && challenge.ExpiresAt > now)
                .ExecuteUpdateAsync(setters => setters.SetProperty(challenge => challenge.UsedAt, now), cancellationToken);
        }
        catch (Exception exception) when (ConcurrencyConflict.IsConflict(exception) && !ConcurrencyConflict.IsDeadlock(exception))
        {
            throw new InvalidTwoFactorChallengeException();
        }

        if (affectedRows is not 1)
            throw new InvalidTwoFactorChallengeException();
    }

    /// <summary>
    /// Checks whether a username and email are available.
    /// </summary>
    ///
    /// <param name="database">The context to run on.</param>
    /// <param name="username">The requested username.</param>
    /// <param name="email">The requested email address.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="UsernameTakenException">The username is already registered as a username or an email address.</exception>
    /// <exception cref="EmailTakenException">The email address is already registered as an email address or a username.</exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Database unique indexes remain authoritative against concurrent registrations within one column, and
    /// <see cref="ThrowIfCredentialTakenAsync"/> maps their violation; across the two columns, only this check applies.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>4.0.0</since>
    private static async Task EnsureCredentialsAvailableAsync(
        AuthDbContext<TUser> database,
        string username,
        string email,
        CancellationToken cancellationToken
    )
    {
        bool usernameTaken = await database.Users
            .AnyAsync(candidate => candidate.Username == username || candidate.Email == username, cancellationToken);

        if (usernameTaken)
            throw new UsernameTakenException();

        bool emailTaken = await database.Users
            .AnyAsync(candidate => candidate.Email == email || candidate.Username == email, cancellationToken);

        if (emailTaken)
            throw new EmailTakenException();
    }

    /// <summary>
    /// Throws the taken-credential exception for a unique violation on the username or email column.
    /// </summary>
    ///
    /// <param name="violation">The provider exception that reports the unique violation.</param>
    /// <param name="username">The username the failed write inserted.</param>
    /// <param name="email">The email address the failed write inserted.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="UsernameTakenException">
    /// The violation names the username index, or the username is now registered as a username or an email address.
    /// </exception>
    /// <exception cref="EmailTakenException">
    /// The violation names the email index, or the email address is now registered as an email address or a username.
    /// </exception>
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Returns without throwing when the violation names neither index and both credentials are still free, so the
    /// caller rethrows the original failure.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private async Task ThrowIfCredentialTakenAsync(
        DbException violation,
        string username,
        string email,
        CancellationToken cancellationToken
    )
    {
        // A context of its own: the failed write's context or transaction can be unusable, as on PostgreSQL.
        await using AuthDbContext<TUser> database = contextFactory.Create();

        bool usernameViolated = NamesUniqueIndex(database, violation, nameof(AuthUser.Username));
        bool emailViolated = NamesUniqueIndex(database, violation, nameof(AuthUser.Email));

        if (usernameViolated && !emailViolated)
            throw new UsernameTakenException();

        if (emailViolated && !usernameViolated)
            throw new EmailTakenException();

        // The provider did not tell which index the write violated, so the stored rows decide.
        await EnsureCredentialsAvailableAsync(database, username, email, cancellationToken);
    }

    /// <summary>
    /// Determines whether a unique violation names the single-column unique index of a user property.
    /// </summary>
    ///
    /// <param name="database">The context whose model holds the index.</param>
    /// <param name="violation">The provider exception that reports the unique violation.</param>
    /// <param name="propertyName">The name of the user property.</param>
    ///
    /// <returns><c>true</c> if the violation names the property's unique index or column; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool NamesUniqueIndex(AuthDbContext<TUser> database, DbException violation, string propertyName)
    {
        IEntityType? entityType = database.Model.FindEntityType(typeof(TUser));
        IProperty? property = entityType?.FindProperty(propertyName);

        if (entityType?.GetTableName() is not { } tableName || property?.GetColumnName() is not { } columnName)
            return false;

        return property.GetContainingIndexes()
            .Where(index => index.IsUnique && index.Properties.Count is 1)
            .Any(index => UniqueViolation.Names(violation, index.GetDatabaseName(), tableName, columnName));
    }

    /// <summary>
    /// Detaches every entity a context tracks, entry by entry.
    /// </summary>
    ///
    /// <param name="database">The context to detach from.</param>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static void DetachAll(AuthDbContext<TUser> database)
    {
        // Sets each entry's state, since only an entry detached that way accepts a reset key afterwards.
        foreach (EntityEntry entry in database.ChangeTracker.Entries().ToList())
        {
            entry.State = EntityState.Detached;
        }
    }

    /// <summary>
    /// Tracks a new user and every new entity reachable from it as added on a context.
    /// </summary>
    ///
    /// <param name="database">The context to track on.</param>
    /// <param name="user">The new user.</param>
    ///
    /// <returns>The entries tracked as added.</returns>
    ///
    /// <remarks>
    /// A reachable entity the scope's context tracks as stored is tracked as unchanged and its navigations are not followed;
    /// one it tracks as added is tracked as added.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private List<EntityEntry> TrackNewUser(AuthDbContext<TUser> database, TUser user)
    {
        // Marks the user and every new entity reachable from it as added, as Add does on the caller's context, and keeps the
        // entities that context tracks as stored unchanged, so they are not inserted again. An entity it tracks as added is
        // new, so the package inserts it and the caller's context accepts the insert afterwards.
        database.ChangeTracker.TrackGraph(user, user, node =>
        {
            bool tracked = !ReferenceEquals(node.Entry.Entity, node.NodeState) && userTracker.IsTrackedAsStored(node.Entry.Entity);

            node.Entry.State = tracked ? EntityState.Unchanged : EntityState.Added;

            return !tracked;
        });

        return
        [
            .. database.ChangeTracker.Entries()
                .Where(entry => entry.State is EntityState.Added)
        ];
    }

    /// <summary>
    /// Copies the saved values of the entities a context inserted.
    /// </summary>
    ///
    /// <param name="added">The entries the context inserted, after its save.</param>
    ///
    /// <returns>The saved values of each inserted entity, keyed by the entity instance.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static Dictionary<object, PropertyValues> ReadInserted(List<EntityEntry> added)
        => added.ToDictionary(entry => entry.Entity, entry => entry.CurrentValues.Clone(), ReferenceEqualityComparer.Instance);
}
