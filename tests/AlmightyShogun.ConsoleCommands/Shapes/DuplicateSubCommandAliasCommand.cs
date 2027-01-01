namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("duplicatealias")]
public sealed class DuplicateSubCommandAliasCommand
{
    [Alias("m")]
    [ConsoleSubCommand("map")]
    public Task MapAsync() => Task.CompletedTask;

    [Alias("M")]
    [ConsoleSubCommand("mine")]
    public Task MineAsync() => Task.CompletedTask;
}
