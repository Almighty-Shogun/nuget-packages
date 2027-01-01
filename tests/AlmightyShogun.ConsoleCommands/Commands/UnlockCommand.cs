namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("unlock")]
public sealed class UnlockCommand
{
    private readonly CommandProbe _probe;

    public UnlockCommand(CommandProbe probe)
    {
        _probe = probe;
        _probe.Constructed();
    }

    public Task ExecuteAsync(params string[] words)
    {
        _probe.Record(["unlock", .. words]);

        return Task.CompletedTask;
    }

    [ConsoleSubCommand("all")]
    public Task UnlockAllAsync()
    {
        _probe.Record(["all"]);

        return Task.CompletedTask;
    }

    [Alias("m")]
    [Example(5)]
    [ConsoleSubCommand("map", "Unlocks a map")]
    public Task UnlockMapAsync(uint uid)
    {
        _probe.Record(["map", uid]);

        return Task.CompletedTask;
    }
}
