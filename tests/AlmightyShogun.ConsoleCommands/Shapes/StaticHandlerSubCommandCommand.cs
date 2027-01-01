namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("statichandler")]
public sealed class StaticHandlerSubCommandCommand
{
    public static Task ExecuteAsync() => Task.CompletedTask;

    [ConsoleSubCommand("run")]
    public Task RunAsync() => Task.CompletedTask;
}
