namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("abstract")]
public abstract class AbstractCommand : ConsoleCommandBase
{
    public Task ExecuteAsync() => Task.CompletedTask;
}
