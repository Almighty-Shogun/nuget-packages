namespace AlmightyShogun.ConsoleCommands.Tests;

[Example(null!)]
[ConsoleCommand("nullexample")]
public sealed class NullExampleCommand
{
    public Task ExecuteAsync() => Task.CompletedTask;
}
