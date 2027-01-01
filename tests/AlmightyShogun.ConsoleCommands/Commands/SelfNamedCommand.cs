namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("self")]
public sealed class SelfNamedCommand
{
    private readonly CommandProbe _probe;

    public SelfNamedCommand(CommandProbe probe)
    {
        _probe = probe;
    }

    [ConsoleSubCommand("self")]
    public Task SelfAsync()
    {
        _probe.Record(["self"]);

        return Task.CompletedTask;
    }
}
