namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("handlersub")]
public sealed class HandlerSubCommandCommand
{
    [ConsoleSubCommand("run")]
    public Task ExecuteAsync() => Task.CompletedTask;
}
