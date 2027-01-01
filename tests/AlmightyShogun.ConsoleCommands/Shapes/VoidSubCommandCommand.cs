namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("voidsub")]
public sealed class VoidSubCommandCommand
{
    [ConsoleSubCommand("run")]
    public void Run() { }
}
