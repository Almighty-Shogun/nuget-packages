namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("hollow")]
public sealed class NullTaskCommand
{
    public Task ExecuteAsync() => null!;
}
