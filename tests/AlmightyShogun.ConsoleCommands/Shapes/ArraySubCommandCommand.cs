namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("arraysub")]
public sealed class ArraySubCommandCommand
{
    [ConsoleSubCommand("run")]
    public Task RunAsync(int[] numbers) => Task.CompletedTask;
}
