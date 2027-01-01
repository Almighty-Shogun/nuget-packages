namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("refsub")]
public sealed class RefSubCommandCommand
{
    [ConsoleSubCommand("run")]
    public Task RunAsync(ref int number) => Task.CompletedTask;
}
