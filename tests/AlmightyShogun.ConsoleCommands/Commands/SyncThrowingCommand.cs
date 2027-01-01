namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("crash")]
public sealed class SyncThrowingCommand
{
    public Task ExecuteAsync() => throw new InvalidOperationException("Crash");
}
