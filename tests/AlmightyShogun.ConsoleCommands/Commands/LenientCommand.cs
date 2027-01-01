namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("lenient", ignoreExtraArgs: true)]
public sealed class LenientCommand
{
    private readonly CommandProbe _probe;

    public LenientCommand(CommandProbe probe)
    {
        _probe = probe;
    }

    public Task ExecuteAsync(int number)
    {
        _probe.Record([number]);

        return Task.CompletedTask;
    }
}
