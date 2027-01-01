namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("strict")]
public sealed class StrictCommand
{
    private readonly CommandProbe _probe;

    public StrictCommand(CommandProbe probe)
    {
        _probe = probe;
        _probe.Constructed();
    }

    public Task ExecuteAsync(int number, string text)
    {
        _probe.Record([number, text]);

        return Task.CompletedTask;
    }
}
