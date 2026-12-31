using System.Reflection;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;

namespace AlmightyShogun.AspNet.Auth.Credentials;

/// <summary>
/// Detects database concurrency conflicts for retry handling.
/// </summary>
///
/// <remarks>
/// Supports EF Core concurrency exceptions and provider-specific write conflicts
/// without requiring direct provider dependencies.
/// </remarks>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
internal static class ConcurrencyConflict
{
    /// <summary>
    /// The provider error numbers that indicate a deadlock or a write conflict, keyed by the namespace of the provider's exception type.
    /// </summary>
    ///
    /// <remarks>
    /// SQL Server reports 1205 for a deadlock victim and 3960 for a snapshot update conflict; MySQL and MariaDB report
    /// 1213 for a deadlock and 1020 for a record changed since it was read. A prefix entry matches every namespace that
    /// starts with it.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static readonly (string Namespace, bool IsPrefix, int[] DeadlockNumbers, int[] ConflictNumbers)[] _providerErrorNumbers =
    [
        ("Microsoft.Data.SqlClient", false, [1205], [3960]),
        ("System.Data.SqlClient", false, [1205], [3960]),
        ("MySql", true, [1213], [1020])
    ];

    /// <summary>
    /// Checks whether a database exception indicates a serialization failure,
    /// deadlock, or supported provider-specific write conflict.
    /// </summary>
    ///
    /// <param name="exception">The database exception.</param>
    ///
    /// <returns>True if the exception indicates a write conflict; otherwise, false.</returns>
    ///
    /// <remarks>
    /// Matches a deadlock, SQLSTATE <c>40001</c>, or a conflict number listed for the provider in
    /// <see cref="_providerErrorNumbers"/>; a timeout or other transient error is not a conflict.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool IsWriteConflict(DbException exception)
    {
        if (IsDeadlockError(exception) || exception.SqlState is "40001")
            return true;

        return HasErrorNumber(exception, ProviderErrorNumbers(exception).ConflictNumbers);
    }

    /// <summary>
    /// Checks whether a database exception indicates a deadlock.
    /// </summary>
    ///
    /// <param name="exception">The database exception.</param>
    ///
    /// <returns>True if the exception indicates a deadlock; otherwise, false.</returns>
    ///
    /// <remarks>
    /// Matches SQLSTATE <c>40P01</c> or a deadlock number listed for the provider in <see cref="_providerErrorNumbers"/>.
    /// SQLSTATE <c>40001</c> alone is not a deadlock: MySQL reports it for deadlock 1213, which the number identifies,
    /// and PostgreSQL for a serialization failure against a concurrent write.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool IsDeadlockError(DbException exception)
        => exception.SqlState is "40P01" || HasErrorNumber(exception, ProviderErrorNumbers(exception).DeadlockNumbers);

    /// <summary>
    /// Checks whether a database exception carries one of the given provider error numbers.
    /// </summary>
    ///
    /// <param name="exception">The database exception.</param>
    /// <param name="errorNumbers">The provider error numbers to match.</param>
    ///
    /// <returns>True if the exception's error number is listed; otherwise, false.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool HasErrorNumber(DbException exception, int[] errorNumbers)
        => errorNumbers.Length > 0 && ErrorNumber(exception) is { } number && errorNumbers.Contains(number);

    /// <summary>
    /// Looks up the deadlock and write conflict error numbers for the provider an exception originates from.
    /// </summary>
    ///
    /// <param name="exception">The database exception.</param>
    ///
    /// <returns>The provider's deadlock and conflict error numbers, both empty for an unlisted provider.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static (int[] DeadlockNumbers, int[] ConflictNumbers) ProviderErrorNumbers(DbException exception)
    {
        string? providerNamespace = exception.GetType().Namespace;

        if (providerNamespace is null)
            return ([], []);

        foreach ((string Namespace, bool IsPrefix, int[] DeadlockNumbers, int[] ConflictNumbers) entry in _providerErrorNumbers)
        {
            bool matches = entry.IsPrefix
                ? providerNamespace.StartsWith(entry.Namespace, StringComparison.Ordinal)
                : providerNamespace.Equals(entry.Namespace, StringComparison.Ordinal);

            if (matches)
                return (entry.DeadlockNumbers, entry.ConflictNumbers);
        }

        return ([], []);
    }

    /// <summary>
    /// Reads a provider-specific error number using reflection.
    /// </summary>
    ///
    /// <param name="exception">The database exception.</param>
    ///
    /// <returns>The error number, or null if unavailable.</returns>
    ///
    /// <remarks>
    /// Excludes inherited DbException properties to avoid reading an HRESULT.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static int? ErrorNumber(DbException exception)
    {
        for (Type? type = exception.GetType(); type is not null && type != typeof(DbException); type = type.BaseType)
        {
            object? value = ReadProperty(type, exception, "Number") ?? ReadProperty(type, exception, "ErrorCode");

            switch (value)
            {
                case int number: return number;
                case Enum code: return Convert.ToInt32(code);
            }
        }

        return null;
    }

    /// <summary>
    /// Reads a public instance property declared directly on a type.
    /// </summary>
    ///
    /// <param name="type">The declaring type.</param>
    /// <param name="exception">The exception instance.</param>
    /// <param name="name">The property name.</param>
    ///
    /// <returns>The property value, or null if unavailable.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static object? ReadProperty(Type type, DbException exception, string name)
        => type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)?.GetValue(exception);

    /// <summary>
    /// Determines whether an exception represents a database concurrency conflict.
    /// </summary>
    ///
    /// <param name="exception">The exception to inspect.</param>
    ///
    /// <returns>True if a concurrency conflict is detected; otherwise, false.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    internal static bool IsConflict(Exception exception)
    {
        if (exception is DbUpdateConcurrencyException)
            return true;

        for (Exception? inner = exception; inner is not null; inner = inner.InnerException)
        {
            if (inner is DbException database && IsWriteConflict(database))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Determines whether an exception represents a database deadlock.
    /// </summary>
    ///
    /// <param name="exception">The exception to inspect.</param>
    ///
    /// <returns>True if a deadlock is detected; otherwise, false.</returns>
    ///
    /// <remarks>
    /// The database rolls the deadlock victim's transaction back, so its writes did not happen and the whole
    /// transaction can be retried. Every deadlock is also a conflict for <see cref="IsConflict"/>.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    internal static bool IsDeadlock(Exception exception)
    {
        for (Exception? inner = exception; inner is not null; inner = inner.InnerException)
        {
            if (inner is DbException database && IsDeadlockError(database))
                return true;
        }

        return false;
    }
}
