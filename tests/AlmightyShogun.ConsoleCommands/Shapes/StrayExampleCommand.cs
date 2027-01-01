namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("strayexample")]
public sealed class StrayExampleCommand
{
    public Task ExecuteAsync() => Task.CompletedTask;

    [Example(1)]
    public Task HelperAsync(int number) => Task.CompletedTask;
}
