using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class UniqueViolationTests
{
    private const string _usernameIndex = "IX_users_Username";

    [Fact]
    public void Find_WhenSqliteReportsAUniqueConstraintInsideASaveFailure_ReturnsTheProviderException()
    {
        SqliteException violation = new("SQLite Error 19: 'UNIQUE constraint failed: users.Username'.", 19, 2067);

        Assert.Same(violation, UniqueViolation.Find(new DbUpdateException("Save failed.", violation)));
    }

    [Theory]
    [InlineData(1299)]
    [InlineData(1555)]
    [InlineData(787)]
    public void Find_WhenSqliteReportsAnotherConstraint_ReturnsNull(int extendedErrorCode)
    {
        SqliteException failure = new("SQLite Error 19: 'constraint failed'.", 19, extendedErrorCode);

        Assert.Null(UniqueViolation.Find(new DbUpdateException("Save failed.", failure)));
    }

    [Theory]
    [InlineData("23505", true)]
    [InlineData("23000", false)]
    [InlineData("40001", false)]
    [InlineData(null, false)]
    public void Find_WhenTheProviderReportsASqlState_ReturnsTheExceptionOnlyForAUniqueViolation(string? sqlState, bool expected)
    {
        TestDbException exception = new(sqlState);

        Assert.Equal(expected, UniqueViolation.Find(exception) is not null);
    }

    [Theory]
    [InlineData("SQLite Error 19: 'UNIQUE constraint failed: users.Username'.", true)]
    [InlineData("SQLite Error 19: 'UNIQUE constraint failed: users.Email'.", false)]
    [InlineData("SQLite Error 19: 'UNIQUE constraint failed: users.UsernameHistory'.", false)]
    [InlineData("SQLite Error 19: 'UNIQUE constraint failed: app_users.Username'.", false)]
    [InlineData("Cannot insert duplicate key row in object 'dbo.users' with unique index 'IX_users_Username'. The duplicate key value is (ada).", true)]
    [InlineData("Cannot insert duplicate key row in object 'dbo.users' with unique index 'IX_users_Email'. The duplicate key value is (ada).", false)]
    [InlineData("Duplicate entry 'ada' for key 'users.IX_users_Username'", true)]
    [InlineData("Duplicate entry 'ada' for key 'IX_users_Username'", true)]
    [InlineData("Duplicate entry 'ada' for key 'IX_users_Email'", false)]
    [InlineData("duplicate key value violates unique constraint \"IX_users_Username\"", true)]
    [InlineData("A unique violation.", false)]
    public void Names_WhenTheMessageNamesAnIndexOrColumn_AnswersWhetherItIsTheUsernames(string message, bool expected)
    {
        TestDbException violation = new("23505", message);

        Assert.Equal(expected, UniqueViolation.Names(violation, _usernameIndex, "users", "Username"));
    }

    [Theory]
    [InlineData(_usernameIndex, true)]
    [InlineData("IX_users_Email", false)]
    public void Names_WhenTheProviderNamesTheConstraint_DecidesByItAlone(string constraintName, bool expected)
    {
        TestDbException violation = new("23505", $"Key (Username)=(ada) already exists. IX_users_Email {_usernameIndex}")
        {
            ConstraintName = constraintName
        };

        Assert.Equal(expected, UniqueViolation.Names(violation, _usernameIndex, "users", "Username"));
    }

    [Theory]
    [InlineData("Microsoft.Data.SqlClient.SqlException", 2601, true)]
    [InlineData("Microsoft.Data.SqlClient.SqlException", 2627, true)]
    [InlineData("Microsoft.Data.SqlClient.SqlException", 547, false)]
    [InlineData("System.Data.SqlClient.SqlException", 2601, true)]
    [InlineData("System.Data.SqlClient.SqlException", 2627, true)]
    [InlineData("MySql.Data.MySqlClient.MySqlException", 1062, true)]
    [InlineData("MySql.Data.MySqlClient.MySqlException", 1213, false)]
    public void Find_WhenAKnownProviderReportsAnErrorNumber_ReturnsTheExceptionOnlyForItsUniqueViolationNumbers(
        string typeName,
        int number,
        bool expected
    )
    {
        DbException exception = ProviderExceptions.WithNumber(typeName, "Number", number);

        Assert.Equal(expected, UniqueViolation.Find(new DbUpdateException("Save failed.", exception)) is not null);
    }

    [Theory]
    [InlineData(1062, true)]
    [InlineData(1213, false)]
    public void Find_WhenMySqlConnectorReportsAnErrorCodeEnum_ReadsItsNumber(int number, bool expected)
    {
        DbException exception = ProviderExceptions.WithEnumCode("MySqlConnector.MySqlException", "ErrorCode", number);

        Assert.Equal(expected, UniqueViolation.Find(exception) is not null);
    }

    [Theory]
    [InlineData(2627)]
    [InlineData(1062)]
    public void Find_WhenAnUnknownProviderReportsAKnownNumber_ReturnsNull(int number)
    {
        DbException exception = ProviderExceptions.WithNumber("Oracle.ManagedDataAccess.Client.OracleException", "Number", number);

        Assert.Null(UniqueViolation.Find(exception));
    }

    // DbException inherits an ErrorCode that holds an HRESULT; read as an error number, it could match the duplicate-key number.
    [Fact]
    public void Find_WhenAKnownProviderDeclaresNoNumber_IgnoresTheInheritedErrorCode()
    {
        DbException exception = ProviderExceptions.WithoutNumber("MySqlConnector.MySqlProtocolException", 1062);

        Assert.Null(UniqueViolation.Find(exception));
    }

    [Fact]
    public void Find_WhenTheViolationIsNestedInOtherExceptions_ReturnsIt()
    {
        TestDbException violation = new("23505");

        Assert.Same(violation, UniqueViolation.Find(new DbUpdateException("Save failed.", new InvalidOperationException("Failed.", violation))));
    }

    [Fact]
    public void Find_WhenNoDatabaseErrorIsInTheChain_ReturnsNull()
    {
        Assert.Null(UniqueViolation.Find(new DbUpdateException("Save failed.", new TimeoutException())));
    }

    [Theory]
    [InlineData("Duplicate entry 'ada' for key 'IX_users_Username'", true)]
    [InlineData("Duplicate entry 'ada' for key 'IX_users_Email'", false)]
    public void Names_WhenTheProviderNamesAnEmptyConstraint_DecidesByTheMessage(string message, bool expected)
    {
        TestDbException violation = new("23505", message) { ConstraintName = "" };

        Assert.Equal(expected, UniqueViolation.Names(violation, _usernameIndex, "users", "Username"));
    }

    [Theory]
    [InlineData("SQLite Error 19: 'UNIQUE constraint failed: users.Username'.", true)]
    [InlineData("Duplicate entry 'ada' for key 'IX_users_Username'", false)]
    public void Names_WhenTheIndexHasNoName_DecidesByTheColumnAlone(string message, bool expected)
    {
        TestDbException violation = new("23505", message);

        Assert.Equal(expected, UniqueViolation.Names(violation, null, "users", "Username"));
    }
}
