namespace AlmightyShogun.ConsoleCommands.Tests;

[Alias("REPEAT")]
[ConsoleCommand("repeat")]
public sealed class RepeatedAliasCommand
{
    public Task ExecuteAsync() => Task.CompletedTask;
}
