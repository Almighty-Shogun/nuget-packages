namespace AlmightyShogun.ConsoleCommands.Tests;

public abstract class PrivateBaseSubCommandBase
{
    [ConsoleSubCommand("hidden")]
    private Task HiddenAsync() => Task.CompletedTask;
}
