namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("wait")]
public sealed class WaitingCommand
{
    private readonly CommandProbe _probe;

    public WaitingCommand(CommandProbe probe)
    {
        _probe = probe;
    }

    public async Task ExecuteAsync(bool linked, CancellationToken cancellationToken)
    {
        _probe.SignalStarted();

        if (!linked)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);

            return;
        }

        using CancellationTokenSource linkedSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        await Task.Delay(Timeout.Infinite, linkedSource.Token);
    }
}
