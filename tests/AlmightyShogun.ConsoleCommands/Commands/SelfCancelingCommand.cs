namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("cancel")]
public sealed class SelfCancelingCommand
{
    public Task ExecuteAsync() => throw new OperationCanceledException("Gave up");
}
