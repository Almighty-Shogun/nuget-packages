using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using System.Runtime.InteropServices;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class ConcurrencyConflictTests
{
    private const string _sqlClient = "Microsoft.Data.SqlClient.SqlException";

    [Fact]
    public void IsConflict_WhenEfCoreReportsAConcurrencyFailure_ReturnsTrueButIsNoDeadlock()
    {
        DbUpdateConcurrencyException exception = new("The row changed since it was read.");

        Assert.True(ConcurrencyConflict.IsConflict(exception));
        Assert.False(ConcurrencyConflict.IsDeadlock(exception));
    }

    [Theory]
    [InlineData("40001", true, false)]
    [InlineData("40P01", true, true)]
    [InlineData("23505", false, false)]
    [InlineData(TestDbException.TransientState, false, false)]
    [InlineData(null, false, false)]
    public void IsConflict_WhenTheProviderReportsASqlState_AnswersByItForEveryProvider(string? sqlState, bool conflict, bool deadlock)
    {
        TestDbException exception = new(sqlState);

        Assert.Equal(conflict, ConcurrencyConflict.IsConflict(exception));
        Assert.Equal(deadlock, ConcurrencyConflict.IsDeadlock(exception));
    }

    [Theory]
    [InlineData(_sqlClient, 1205, true, true)]
    [InlineData(_sqlClient, 3960, true, false)]
    [InlineData(_sqlClient, 2627, false, false)]
    [InlineData("System.Data.SqlClient.SqlException", 1205, true, true)]
    [InlineData("System.Data.SqlClient.SqlException", 3960, true, false)]
    [InlineData("MySql.Data.MySqlClient.MySqlException", 1213, true, true)]
    [InlineData("MySql.Data.MySqlClient.MySqlException", 1020, true, false)]
    [InlineData("MySql.Data.MySqlClient.MySqlException", 1062, false, false)]
    public void IsConflict_WhenAKnownProviderReportsAnErrorNumber_AnswersByThatProvidersNumbers(
        string typeName,
        int number,
        bool conflict,
        bool deadlock
    )
    {
        Exception exception = ProviderExceptions.WithNumber(typeName, "Number", number);

        Assert.Equal(conflict, ConcurrencyConflict.IsConflict(exception));
        Assert.Equal(deadlock, ConcurrencyConflict.IsDeadlock(exception));
    }

    [Theory]
    [InlineData(1213, true, true)]
    [InlineData(1020, true, false)]
    [InlineData(1062, false, false)]
    public void IsConflict_WhenMySqlConnectorReportsAnErrorCodeEnum_ReadsItsNumber(int number, bool conflict, bool deadlock)
    {
        Exception exception = ProviderExceptions.WithEnumCode("MySqlConnector.MySqlException", "ErrorCode", number);

        Assert.Equal(conflict, ConcurrencyConflict.IsConflict(exception));
        Assert.Equal(deadlock, ConcurrencyConflict.IsDeadlock(exception));
    }

    // Each provider's numbers are its own: SQL Server's deadlock number means nothing from another provider.
    [Theory]
    [InlineData(1205)]
    [InlineData(1213)]
    [InlineData(3960)]
    public void IsConflict_WhenAnUnknownProviderReportsAKnownNumber_ReturnsFalse(int number)
    {
        Exception exception = ProviderExceptions.WithNumber("Oracle.ManagedDataAccess.Client.OracleException", "Number", number);

        Assert.False(ConcurrencyConflict.IsConflict(exception));
        Assert.False(ConcurrencyConflict.IsDeadlock(exception));
    }

    // DbException inherits an ErrorCode that holds an HRESULT; read as an error number, it could match a deadlock number.
    [Fact]
    public void IsDeadlock_WhenAKnownProviderDeclaresNoNumber_IgnoresTheInheritedErrorCode()
    {
        Exception exception = ProviderExceptions.WithoutNumber("MySqlConnector.MySqlProtocolException", 1213);

        Assert.Equal(1213, ((ExternalException)exception).ErrorCode);
        Assert.False(ConcurrencyConflict.IsConflict(exception));
        Assert.False(ConcurrencyConflict.IsDeadlock(exception));
    }

    [Fact]
    public void IsConflict_WhenSqliteReportsABusyDatabase_ReturnsFalse()
    {
        SqliteException exception = new("SQLite Error 5: 'database is locked'.", 5);

        Assert.False(ConcurrencyConflict.IsConflict(exception));
        Assert.False(ConcurrencyConflict.IsDeadlock(exception));
    }

    [Fact]
    public void IsConflict_WhenTheProviderErrorIsNestedInOtherExceptions_FindsIt()
    {
        InvalidOperationException exception = new("The save failed.", new DbUpdateException("Save failed.", TestDbException.Deadlock()));

        Assert.True(ConcurrencyConflict.IsConflict(exception));
        Assert.True(ConcurrencyConflict.IsDeadlock(exception));
    }

    [Fact]
    public void IsConflict_WhenNoDatabaseErrorIsInTheChain_ReturnsFalse()
    {
        InvalidOperationException exception = new("The save failed.", new TimeoutException());

        Assert.False(ConcurrencyConflict.IsConflict(exception));
        Assert.False(ConcurrencyConflict.IsDeadlock(exception));
    }
}
