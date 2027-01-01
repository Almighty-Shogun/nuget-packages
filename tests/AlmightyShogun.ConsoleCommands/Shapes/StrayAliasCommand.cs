namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("strayalias")]
public sealed class StrayAliasCommand
{
    public Task ExecuteAsync() => Task.CompletedTask;

    [Alias("h")]
    public Task HelperAsync() => Task.CompletedTask;
}
