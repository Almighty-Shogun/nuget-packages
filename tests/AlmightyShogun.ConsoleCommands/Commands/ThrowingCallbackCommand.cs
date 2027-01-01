namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("callback")]
public sealed class ThrowingCallbackCommand
{
    private readonly CommandProbe _probe;

    public ThrowingCallbackCommand(CommandProbe probe)
    {
        _probe = probe;
    }

    public async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        await using CancellationTokenRegistration registration = cancellationToken.Register(
            static () => throw new InvalidOperationException("Callback failed")
        );

        _probe.SignalStarted();

        await Task.Delay(Timeout.Infinite, cancellationToken);
    }
}
