namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("ledger")]
public sealed class LedgerCommand
{
    private readonly CommandProbe _probe;

    private readonly ScopedDependency _dependency;

    public LedgerCommand(CommandProbe probe, ScopedDependency dependency)
    {
        _probe = probe;
        _dependency = dependency;
    }

    [ConsoleSubCommand("show")]
    public Task ShowAsync()
    {
        _probe.Record([_dependency, _dependency.IsDisposed]);

        return Task.CompletedTask;
    }
}
