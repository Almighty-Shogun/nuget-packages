using System.Data.Common;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

public sealed class CommandRule(Func<string, bool> matches, Func<DbCommand, Task> action, int times)
{
    public int Remaining { get; set; } = times;

    public Func<string, bool> Matches { get; } = matches;

    public Func<DbCommand, Task> Action { get; } = action;
}
