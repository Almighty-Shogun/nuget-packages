using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

// Runs an action before each matching SQL command, so a test can fail a statement or slip a concurrent write in front of it.
public sealed class CommandHook : DbCommandInterceptor
{
    public IReadOnlyList<string> Executed
    {
        get
        {
            lock (_lock)
            {
                return [.. _executed];
            }
        }
    }

    private readonly Lock _lock = new();

    private readonly List<string> _executed = [];

    private readonly List<CommandRule> _rules = [];

    public void On(Func<string, bool> matches, Func<DbCommand, Task> action, int times = int.MaxValue)
    {
        lock (_lock)
        {
            _rules.Add(new CommandRule(matches, action, times));
        }
    }

    public void Throw(Func<string, bool> matches, Func<Exception> exception, int times = int.MaxValue)
        => On(matches, _ => Task.FromException(exception()), times);

    public void Clear()
    {
        lock (_lock)
        {
            _rules.Clear();
        }
    }

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default
    )
    {
        await RunAsync(command);

        return result;
    }

    public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default
    )
    {
        await RunAsync(command);

        return result;
    }

    public override async ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<object> result,
        CancellationToken cancellationToken = default
    )
    {
        await RunAsync(command);

        return result;
    }

    private async Task RunAsync(DbCommand command)
    {
        List<CommandRule> due = [];

        lock (_lock)
        {
            _executed.Add(command.CommandText);

            foreach (CommandRule rule in _rules.Where(candidate => candidate.Remaining > 0 && candidate.Matches(command.CommandText)))
            {
                // Spends the rule before its action runs, so an action that issues commands of its own cannot re-enter it.
                rule.Remaining--;
                due.Add(rule);
            }
        }

        foreach (CommandRule rule in due)
        {
            await rule.Action(command);
        }
    }
}
