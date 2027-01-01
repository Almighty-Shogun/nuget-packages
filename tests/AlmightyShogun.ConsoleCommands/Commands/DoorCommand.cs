namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("door")]
public sealed class DoorCommand
{
    private readonly CommandProbe _probe;

    public DoorCommand(CommandProbe probe)
    {
        _probe = probe;
        _probe.Constructed();
    }

    [ConsoleSubCommand("close")]
    public Task CloseAsync()
    {
        _probe.Record(["close"]);

        return Task.CompletedTask;
    }

    [Alias("o")]
    [ConsoleSubCommand("open", "Opens the door")]
    public Task OpenAsync()
    {
        _probe.Record(["open"]);

        return Task.CompletedTask;
    }
}
