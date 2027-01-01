namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("missing")]
public sealed class MissingHandlerCommand
{
    public static Task ExecuteAsync() => Task.CompletedTask;
}
