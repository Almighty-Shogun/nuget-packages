namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("protectedhandler")]
public sealed class ProtectedBaseHandlerCommand : ProtectedBaseHandlerBase
{
    [ConsoleSubCommand("run")]
    public Task RunAsync() => Task.CompletedTask;
}
