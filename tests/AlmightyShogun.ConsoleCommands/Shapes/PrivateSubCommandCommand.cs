namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("privatesub")]
public sealed class PrivateSubCommandCommand
{
    [ConsoleSubCommand("hidden")]
    private Task HiddenAsync() => Task.CompletedTask;
}
