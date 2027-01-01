namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("token")]
public sealed class TokenCommand
{
    private readonly CommandProbe _probe;

    public TokenCommand(CommandProbe probe)
    {
        _probe = probe;
    }

    public Task ExecuteAsync(string text, CancellationToken cancellationToken = default)
    {
        _probe.Record([text, cancellationToken]);

        return Task.CompletedTask;
    }
}
