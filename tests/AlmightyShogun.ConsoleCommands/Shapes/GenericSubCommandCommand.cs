namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("genericsub")]
public sealed class GenericSubCommandCommand
{
    [ConsoleSubCommand("run")]
    public Task RunAsync<T>() => Task.CompletedTask;
}
