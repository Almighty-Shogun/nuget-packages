namespace AlmightyShogun.ConsoleCommands.Tests;

public abstract class StaticBaseSubCommandBase
{
    [ConsoleSubCommand("shared")]
    public static Task SharedAsync() => Task.CompletedTask;
}
