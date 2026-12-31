using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace AlmightyShogun.AspNet.Auth.Credentials;

/// <summary>
/// Keeps the scope's context in step with the users the package returns and the entities it inserts for the caller.
/// </summary>
///
/// <typeparam name="TUser">The application's user entity.</typeparam>
/// <param name="databaseContext">The scope's authentication database context.</param>
///
/// <remarks>
/// It only reads through the scope's context and never saves through it.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
internal sealed class AuthUserTracker<TUser>(AuthDbContext<TUser> databaseContext) where TUser : AuthUser
{
    /// <summary>
    /// Gets the user to return by a tracking query on the scope's context, after the package's unit committed.
    /// </summary>
    ///
    /// <param name="user">The user the package read without tracking.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>
    /// The instance the scope's context tracks, or <paramref name="user"/> attached without its navigations when that
    /// context's query does not return the user.
    /// </returns>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// An instance the context already tracks is returned, with the stored values of every property not modified there.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public async Task<TUser> TrackAsync(TUser user, CancellationToken cancellationToken)
    {
        EntityEntry<TUser>? tracked = databaseContext.Users.Local.FindEntry(user.Id);

        if (tracked is not null)
        {
            await RefreshUnmodifiedAsync(databaseContext.Entry(tracked.Entity), cancellationToken);
        }

        // A tracking query on the scope's context, as the consumer's own query would be: it returns the instance the context
        // already tracks, and tracks the navigations the consumer includes automatically with the entities it already tracks.
        TUser? loaded = await databaseContext.Users.FirstOrDefaultAsync(candidate => candidate.Id == user.Id, cancellationToken);

        if (loaded is not null)
            return loaded;

        if (tracked is not null)
            return tracked.Entity;

        // The consumer's query hides the user, such as by a query filter. Attaches the user alone: its navigations can hold
        // another instance of an entity the context already tracks, and attaching the graph would throw after the commit.
        databaseContext.Entry(user).State = EntityState.Unchanged;

        return user;
    }

    /// <summary>
    /// Gets the user of a session result as <see cref="TrackAsync(TUser, CancellationToken)"/> does.
    /// </summary>
    ///
    /// <param name="session">The session result, holding the user the package read without tracking.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <returns>A copy of the session result with the user to return.</returns>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public async Task<AuthSessionResult<TUser>> TrackAsync(AuthSessionResult<TUser> session, CancellationToken cancellationToken) => new()
    {
        User = await TrackAsync(session.User, cancellationToken),
        AccessToken = session.AccessToken,
        RefreshToken = session.RefreshToken
    };

    /// <summary>
    /// Tracks a user the package inserted in the scope's context, with the navigations its query includes automatically.
    /// </summary>
    ///
    /// <param name="user">The caller's user, after the package's insert committed.</param>
    /// <param name="inserted">The saved values of each entity the package inserted, keyed by the entity instance.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// The entities the context tracks as added become unchanged, as <see cref="AcceptInserted"/> leaves them; an untracked
    /// user is attached without its navigations.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public async Task TrackInsertedAsync(
        TUser user,
        IReadOnlyDictionary<object, PropertyValues> inserted,
        CancellationToken cancellationToken
    )
    {
        AcceptInserted(inserted);

        if (databaseContext.Entry(user).State is EntityState.Detached)
        {
            // Attaches the caller's user alone, for the same reason as the fallback of TrackAsync.
            databaseContext.Entry(user).State = EntityState.Unchanged;
        }

        // Returns the caller's instance by identity resolution and loads the navigations the consumer includes automatically.
        await databaseContext.Users.FirstOrDefaultAsync(candidate => candidate.Id == user.Id, cancellationToken);
    }

    /// <summary>
    /// Determines whether the scope's context tracks an entity as stored in the database.
    /// </summary>
    ///
    /// <param name="entity">The entity.</param>
    ///
    /// <returns><c>true</c> if the scope's context tracks the entity in a state other than added; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public bool IsTrackedAsStored(object entity) => databaseContext.Entry(entity).State is not (EntityState.Detached or EntityState.Added);

    /// <summary>
    /// Marks the entities the scope's context tracks as added unchanged, with the values the package's insert saved.
    /// </summary>
    ///
    /// <param name="inserted">The saved values of each entity the package inserted, keyed by the entity instance.</param>
    ///
    /// <remarks>
    /// Entities the scope's context does not track as added are left as they are.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public void AcceptInserted(IReadOnlyDictionary<object, PropertyValues> inserted)
    {
        foreach ((object entity, PropertyValues values) in inserted)
        {
            EntityEntry entry = databaseContext.Entry(entity);

            if (entry.State is not EntityState.Added) continue;

            // Takes the keys the package's insert generated, so the entry and its dependents' keys match the stored row.
            foreach (PropertyEntry property in entry.Properties.Where(candidate => candidate.IsTemporary))
            {
                property.CurrentValue = values[property.Metadata.Name];
                property.IsTemporary = false;
            }

            entry.State = EntityState.Unchanged;
        }
    }

    /// <summary>
    /// Sets every property of a tracked user that is not modified to its stored value, leaving it unmodified.
    /// </summary>
    ///
    /// <param name="entry">The user's entry in the scope's context.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ///
    /// <exception cref="OperationCanceledException">
    /// The operation was canceled.
    /// </exception>
    ///
    /// <remarks>
    /// Keys and entries that are not unchanged or modified are left alone, as is an entry whose row no longer exists.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static async Task RefreshUnmodifiedAsync(EntityEntry<TUser> entry, CancellationToken cancellationToken)
    {
        if (entry.State is not (EntityState.Unchanged or EntityState.Modified)) return;

        PropertyValues? stored = await entry.GetDatabaseValuesAsync(cancellationToken);

        if (stored is null) return;

        // Takes the stored values of every property the consumer has not changed, as both its original and current value, so
        // the package's writes, such as a rehashed password or a concurrency token the database regenerates, do not stay stale
        // there. The consumer's own pending changes are kept.
        List<PropertyEntry> unmodified =
        [
            .. entry.Properties
                .Where(candidate => !candidate.IsModified && !candidate.Metadata.IsPrimaryKey())
        ];

        foreach (PropertyEntry property in unmodified)
        {
            object? value = stored[property.Metadata];

            property.OriginalValue = value;
            property.CurrentValue = value;
            property.IsModified = false;
        }
    }
}
