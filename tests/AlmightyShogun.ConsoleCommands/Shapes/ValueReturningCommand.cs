namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("returning")]
public sealed class ValueReturningCommand
{
    public Task<int> ExecuteAsync() => Task.FromResult(1);
}
