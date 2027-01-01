namespace AlmightyShogun.ConsoleCommands.Tests;

[Alias("e")]
[ConsoleCommand("echo")]
public sealed class EchoCommand
{
    private readonly CommandProbe _probe;

    public EchoCommand(CommandProbe probe)
    {
        _probe = probe;
        _probe.Constructed();
    }

    public Task ExecuteAsync(params string[] words)
    {
        _probe.Record([.. words]);

        return Task.CompletedTask;
    }
}
