namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("tail")]
public sealed class TailCommand
{
    private readonly CommandProbe _probe;

    public TailCommand(CommandProbe probe)
    {
        _probe = probe;
        _probe.Constructed();
    }

    public Task ExecuteAsync(string first, params int[] rest)
    {
        _probe.Record([first, rest]);

        return Task.CompletedTask;
    }
}
