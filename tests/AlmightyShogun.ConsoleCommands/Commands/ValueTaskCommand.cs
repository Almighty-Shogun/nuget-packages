namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("value")]
public sealed class ValueTaskCommand
{
    private readonly CommandProbe _probe;

    public ValueTaskCommand(CommandProbe probe)
    {
        _probe = probe;
    }

    public ValueTask ExecuteAsync(int number)
    {
        _probe.Record([number]);

        return ValueTask.CompletedTask;
    }
}
