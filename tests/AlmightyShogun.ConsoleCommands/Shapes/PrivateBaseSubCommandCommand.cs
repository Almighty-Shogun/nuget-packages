namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("privatebasesub")]
public sealed class PrivateBaseSubCommandCommand : PrivateBaseSubCommandBase
{
    public Task ExecuteAsync(params string[] words) => Task.CompletedTask;
}
