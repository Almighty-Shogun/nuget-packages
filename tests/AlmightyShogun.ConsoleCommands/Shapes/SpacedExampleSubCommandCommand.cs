namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("spacedexample")]
public sealed class SpacedExampleSubCommandCommand
{
    [Example("two words")]
    [ConsoleSubCommand("run")]
    public Task RunAsync(string text) => Task.CompletedTask;
}
