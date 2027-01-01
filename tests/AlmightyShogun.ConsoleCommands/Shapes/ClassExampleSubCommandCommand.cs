namespace AlmightyShogun.ConsoleCommands.Tests;

[Example("map")]
[ConsoleCommand("classexample")]
public sealed class ClassExampleSubCommandCommand
{
    [ConsoleSubCommand("map")]
    public Task MapAsync() => Task.CompletedTask;
}
