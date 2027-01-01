namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("generichandler")]
public sealed class GenericHandlerCommand
{
    public Task ExecuteAsync<T>() => Task.CompletedTask;
}
