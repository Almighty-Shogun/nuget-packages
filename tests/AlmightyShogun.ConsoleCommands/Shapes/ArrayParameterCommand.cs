namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("array")]
public sealed class ArrayParameterCommand
{
    public Task ExecuteAsync(int[] numbers) => Task.CompletedTask;
}
