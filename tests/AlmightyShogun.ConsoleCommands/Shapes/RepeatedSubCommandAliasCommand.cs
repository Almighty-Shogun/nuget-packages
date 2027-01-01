namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("repeatedsub")]
public sealed class RepeatedSubCommandAliasCommand
{
    [Alias("MAP")]
    [ConsoleSubCommand("map")]
    public Task MapAsync() => Task.CompletedTask;
}
