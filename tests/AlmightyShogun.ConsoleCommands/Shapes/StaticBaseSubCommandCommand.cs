namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("staticbasesub")]
public sealed class StaticBaseSubCommandCommand : StaticBaseSubCommandBase
{
    public Task ExecuteAsync(params string[] words) => Task.CompletedTask;
}
