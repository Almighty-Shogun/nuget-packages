namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("missing")]
public sealed class MissingHandlerCommand
{
    public Task RunAsync() => Task.CompletedTask;
}
