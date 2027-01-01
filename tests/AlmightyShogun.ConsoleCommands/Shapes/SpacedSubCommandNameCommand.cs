namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("spacedname")]
public sealed class SpacedSubCommandNameCommand
{
    [ConsoleSubCommand("two words")]
    public Task RunAsync() => Task.CompletedTask;
}
