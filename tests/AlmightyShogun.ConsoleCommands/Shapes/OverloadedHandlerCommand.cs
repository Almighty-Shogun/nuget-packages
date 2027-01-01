namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("overloaded")]
public sealed class OverloadedHandlerCommand
{
    public Task ExecuteAsync() => Task.CompletedTask;

    public Task ExecuteAsync(int number) => Task.CompletedTask;
}
