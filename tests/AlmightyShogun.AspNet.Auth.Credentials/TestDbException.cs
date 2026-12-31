using System.Data.Common;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

// A provider error with a chosen SQLSTATE, so a test can make the database report a conflict, a deadlock or a plain failure.
public sealed class TestDbException(string? sqlState, string message = "An injected database failure.") : DbException(message)
{
    // The violated constraint, as PostgreSQL's exception names it.
    public string? ConstraintName { get; init; }

    public const string TransientState = "08001";

    public override string? SqlState { get; } = sqlState;

    public static TestDbException Conflict() => new("40001");

    public static TestDbException Deadlock() => new("40P01");

    public static TestDbException Failure() => new(null);

    // A lost connection: no conflict to the package, but a failure a retrying execution strategy runs again.
    public static TestDbException Transient() => new(TransientState);
}
