using System.Transactions;

namespace AlmightyShogun.AspNet.Auth.Credentials;

/// <summary>
/// Refuses a package call while its caller holds an open transaction.
/// </summary>
///
/// <typeparam name="TUser">The application's user entity.</typeparam>
/// <param name="databaseContext">The scope's authentication database context.</param>
///
/// <remarks>
/// The package writes through connections of its own, so a write behind a lock the caller's transaction holds would wait
/// for that transaction until the database's lock timeout.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
internal sealed class AuthCallerTransactionGuard<TUser>(AuthDbContext<TUser> databaseContext) where TUser : AuthUser
{
    /// <summary>
    /// Ensures that neither the scope's context nor an ambient transaction scope holds an open transaction.
    /// </summary>
    ///
    /// <param name="methodName">The name of the package method being called.</param>
    ///
    /// <exception cref="InvalidOperationException">
    /// The scope's context has an open transaction, or an ambient transaction exists.
    /// </exception>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    public void EnsureNoTransaction(string methodName)
    {
        if (databaseContext.Database.CurrentTransaction is null && Transaction.Current is null) return;

        throw new InvalidOperationException($"Commit or roll back the open transaction before calling {methodName}.");
    }
}
