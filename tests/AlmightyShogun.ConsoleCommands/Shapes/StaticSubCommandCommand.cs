namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("staticsub")]
public sealed class StaticSubCommandCommand
{
    [ConsoleSubCommand("shared")]
    public static Task SharedAsync() => Task.CompletedTask;
}
