namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("enumerable")]
public sealed class EnumerableParamsCommand
{
    public Task ExecuteAsync(params IEnumerable<string> names) => Task.CompletedTask;
}
