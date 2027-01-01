namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("ref")]
public sealed class RefParameterCommand
{
    public Task ExecuteAsync(ref int number) => Task.CompletedTask;
}
