namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("privatehandler")]
public sealed class PrivateHandlerSubCommandCommand
{
    [ConsoleSubCommand("run")]
    public Task RunAsync() => Task.CompletedTask;

    private Task ExecuteAsync() => Task.CompletedTask;
}
