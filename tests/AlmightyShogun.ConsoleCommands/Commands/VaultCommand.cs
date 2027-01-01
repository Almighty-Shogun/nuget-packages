namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("vault")]
public sealed class VaultCommand
{
    private readonly CommandProbe _probe;

    public VaultCommand(CommandProbe probe)
    {
        _probe = probe;
    }

    [Alias("b")]
    [ConsoleSubCommand("break")]
    public async Task BreakAsync()
    {
        await Task.Yield();

        throw new InvalidOperationException("Broken");
    }

    [ConsoleSubCommand("wait")]
    public async Task WaitAsync(bool linked, CancellationToken cancellationToken)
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
