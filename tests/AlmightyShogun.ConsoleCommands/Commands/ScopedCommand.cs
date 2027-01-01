namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("scoped")]
public sealed class ScopedCommand
{
    private readonly CommandProbe _probe;

    private readonly ScopedDependency _dependency;

    public ScopedCommand(CommandProbe probe, ScopedDependency dependency)
    {
        _probe = probe;
        _dependency = dependency;
    }

    public Task ExecuteAsync()
    {
        _probe.Record([_dependency, _dependency.IsDisposed]);

        return Task.CompletedTask;
    }
}
