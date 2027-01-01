namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("hero")]
public sealed class HeroCommand : HeroCommandBase
{
    private readonly CommandProbe _probe;

    public HeroCommand(CommandProbe probe)
    {
        _probe = probe;
    }

    public override Task SetLevelAsync(int level)
    {
        _probe.Record(["level", level]);

        return Task.CompletedTask;
    }

    public Task ExecuteAsync(params string[] words)
    {
        _probe.Record(["execute", .. words]);

        return Task.CompletedTask;
    }
}
