namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("valuesub")]
public sealed class ValueReturningSubCommandCommand
{
    [ConsoleSubCommand("count")]
    public Task<int> CountAsync() => Task.FromResult(1);
}
