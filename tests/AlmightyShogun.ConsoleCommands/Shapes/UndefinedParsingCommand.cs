namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("undefined", ArgumentParsing = (ArgumentParsingMode)99)]
public sealed class UndefinedParsingCommand
{
    public Task ExecuteAsync() => Task.CompletedTask;
}
