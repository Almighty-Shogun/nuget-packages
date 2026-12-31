using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

// Reports 0 affected rows for matching statements, as a provider that counts only changed rows does, such as MySQL with UseAffectedRows.
public sealed class AffectedRowsHook : DbCommandInterceptor
{
    private Func<DbCommand, bool>? _reportsZero;

    public void ReportZeroFor(Func<DbCommand, bool> matches) => _reportsZero = matches;

    public override ValueTask<int> NonQueryExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        int result,
        CancellationToken cancellationToken = default
    ) => ValueTask.FromResult(_reportsZero?.Invoke(command) is true ? 0 : result);
}
