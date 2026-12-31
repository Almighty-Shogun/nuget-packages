using System.Reflection;
using System.Data.Common;

namespace AlmightyShogun.AspNet.Auth.Credentials;

/// <summary>
/// Detects unique-constraint violations and the index they name, without requiring direct provider dependencies.
/// </summary>
///
/// <author>Almighty-Shogun</author>
/// <since>Unreleased</since>
internal static class UniqueViolation
{
    /// <summary>
    /// The provider error numbers that indicate a unique violation, keyed by the namespace of the provider's exception type and
    /// the property that carries the number.
    /// </summary>
    ///
    /// <remarks>
    /// SQLite reports extended code 2067, SQL Server 2601 for a unique index and 2627 for a unique constraint, and MySQL and
    /// MariaDB 1062. A prefix entry matches every namespace that starts with it.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static readonly (string Namespace, bool IsPrefix, string Property, int[] Numbers)[] _providerErrorNumbers =
    [
        ("Microsoft.Data.Sqlite", false, "SqliteExtendedErrorCode", [2067]),
        ("Microsoft.Data.SqlClient", false, "Number", [2601, 2627]),
        ("System.Data.SqlClient", false, "Number", [2601, 2627]),
        ("MySql", true, "Number", [1062]),
        ("MySql", true, "ErrorCode", [1062])
    ];

    /// <summary>
    /// Determines whether a database exception reports a unique violation.
    /// </summary>
    ///
    /// <param name="exception">The database exception.</param>
    ///
    /// <returns><c>true</c> if it reports SQLSTATE <c>23505</c> or a number listed for its provider; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool IsUniqueViolation(DbException exception)
    {
        if (exception.SqlState is "23505")
            return true;

        string? providerNamespace = exception.GetType().Namespace;

        if (providerNamespace is null)
            return false;

        foreach ((string Namespace, bool IsPrefix, string Property, int[] Numbers) entry in _providerErrorNumbers)
        {
            bool matches = entry.IsPrefix
                ? providerNamespace.StartsWith(entry.Namespace, StringComparison.Ordinal)
                : providerNamespace.Equals(entry.Namespace, StringComparison.Ordinal);

            if (matches && ErrorNumber(exception, entry.Property) is { } number && entry.Numbers.Contains(number))
                return true;
        }

        return false;
    }

    /// <summary>
    /// Reads a provider-specific error number using reflection.
    /// </summary>
    ///
    /// <param name="exception">The database exception.</param>
    /// <param name="name">The name of the property that carries the number.</param>
    ///
    /// <returns>The error number, or <c>null</c> if unavailable.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static int? ErrorNumber(DbException exception, string name)
    {
        // Stops at DbException, so its inherited ErrorCode, an HRESULT, is never read.
        for (Type? type = exception.GetType(); type is not null && type != typeof(DbException); type = type.BaseType)
        {
            switch (ReadProperty(type, exception, name))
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
    /// <returns>The property value, or <c>null</c> if unavailable.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static object? ReadProperty(Type type, DbException exception, string name)
        => type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)?.GetValue(exception);

    /// <summary>
    /// Reads the name of the violated constraint, where the provider's exception carries one.
    /// </summary>
    ///
    /// <param name="exception">The database exception.</param>
    ///
    /// <returns>The constraint name, or <c>null</c> if unavailable.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static string? ReadConstraintName(DbException exception)
    {
        for (Type? type = exception.GetType(); type is not null && type != typeof(DbException); type = type.BaseType)
        {
            if (ReadProperty(type, exception, "ConstraintName") is string name)
                return name;
        }

        return null;
    }

    /// <summary>
    /// Determines whether a message names a table-qualified column as a whole identifier.
    /// </summary>
    ///
    /// <param name="message">The provider's message.</param>
    /// <param name="qualifiedColumn">The column, qualified by its table.</param>
    ///
    /// <returns><c>true</c> if the message names the column; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool NamesColumn(string message, string qualifiedColumn)
    {
        int start = message.IndexOf(qualifiedColumn, StringComparison.Ordinal);

        while (start >= 0)
        {
            int end = start + qualifiedColumn.Length;

            bool startsIdentifier = start is 0 || !IsIdentifierCharacter(message[start - 1]);
            bool endsIdentifier = end == message.Length || !IsIdentifierCharacter(message[end]);

            if (startsIdentifier && endsIdentifier)
                return true;

            start = message.IndexOf(qualifiedColumn, start + 1, StringComparison.Ordinal);
        }

        return false;
    }

    /// <summary>
    /// Determines whether a character can be part of an unquoted identifier.
    /// </summary>
    ///
    /// <param name="character">The character.</param>
    ///
    /// <returns><c>true</c> if it is an ASCII letter, digit or underscore; otherwise, <c>false</c>.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    private static bool IsIdentifierCharacter(char character) => char.IsAsciiLetterOrDigit(character) || character is '_';

    /// <summary>
    /// Finds the provider exception that reports a unique violation in an exception or its inner exceptions.
    /// </summary>
    ///
    /// <param name="exception">The exception to inspect.</param>
    ///
    /// <returns>The provider exception, or <c>null</c> if none reports a unique violation.</returns>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    internal static DbException? Find(Exception exception)
    {
        for (Exception? inner = exception; inner is not null; inner = inner.InnerException)
        {
            if (inner is DbException database && IsUniqueViolation(database))
                return database;
        }

        return null;
    }

    /// <summary>
    /// Determines whether a unique violation names an index or its column.
    /// </summary>
    ///
    /// <param name="violation">The provider exception that reports the unique violation.</param>
    /// <param name="indexName">The index's database name, or <c>null</c> when it has none.</param>
    /// <param name="tableName">The table of the indexed column.</param>
    /// <param name="columnName">The indexed column.</param>
    ///
    /// <returns><c>true</c> if the violation names the index or the table-qualified column; otherwise, <c>false</c>.</returns>
    ///
    /// <remarks>
    /// A constraint name the exception carries decides alone; otherwise the provider's message is searched.
    /// </remarks>
    ///
    /// <author>Almighty-Shogun</author>
    /// <since>Unreleased</since>
    internal static bool Names(DbException violation, string? indexName, string tableName, string columnName)
    {
        // PostgreSQL names the violated constraint exactly.
        if (ReadConstraintName(violation) is { Length: > 0 } constraintName)
            return constraintName.Equals(indexName, StringComparison.Ordinal);

        string message = violation.Message;

        // SQL Server, MySQL and MariaDB quote the index name, MySQL 8 after its table; SQLite names the table and column.
        bool namesIndex = indexName is { Length: > 0 } && (
            message.Contains($"'{indexName}'", StringComparison.Ordinal) ||
            message.Contains($".{indexName}'", StringComparison.Ordinal) ||
            message.Contains($"\"{indexName}\"", StringComparison.Ordinal));

        return namesIndex || NamesColumn(message, $"{tableName}.{columnName}");
    }
}
