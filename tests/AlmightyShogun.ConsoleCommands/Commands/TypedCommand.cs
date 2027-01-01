namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("typed", "Takes a count and a color")]
public sealed class TypedCommand
{
    private readonly CommandProbe _probe;

    public TypedCommand(CommandProbe probe)
    {
        _probe = probe;
        _probe.Constructed();
    }

    public Task ExecuteAsync(int count, Color color)
    {
        _probe.Record([count, color]);

        return Task.CompletedTask;
    }
}
