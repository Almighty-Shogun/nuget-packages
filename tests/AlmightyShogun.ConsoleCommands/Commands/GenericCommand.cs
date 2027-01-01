namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("generic")]
public sealed class GenericCommand<T> : ConsoleCommandBase
{
    public Task ExecuteAsync() => Task.CompletedTask;
}
