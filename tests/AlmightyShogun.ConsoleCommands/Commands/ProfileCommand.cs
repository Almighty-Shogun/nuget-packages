namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("profile", ignoreExtraArgs: true)]
public sealed class ProfileCommand
{
    private readonly CommandProbe _probe;

    public ProfileCommand(CommandProbe probe)
    {
        _probe = probe;
        _probe.Constructed();
    }

    [ConsoleSubCommand("exact")]
    public Task ExactAsync(int number)
    {
        _probe.Record(["exact", number]);

        return Task.CompletedTask;
    }

    [ConsoleSubCommand("level")]
    public Task LevelAsync(int level, int bonus = 5)
    {
        _probe.Record(["level", level, bonus]);

        return Task.CompletedTask;
    }

    [ConsoleSubCommand("loose", ignoreExtraArgs: true)]
    public Task LooseAsync(int number)
    {
        _probe.Record(["loose", number]);

        return Task.CompletedTask;
    }

    [ConsoleSubCommand("paint")]
    public Task PaintAsync(Color color)
    {
        _probe.Record(["paint", color]);

        return Task.CompletedTask;
    }

    [ConsoleSubCommand("tag")]
    public Task TagAsync(string name, params int[] values)
    {
        _probe.Record(["tag", name, values]);

        return Task.CompletedTask;
    }

    [ConsoleSubCommand("token")]
    public Task TokenAsync(string text, CancellationToken cancellationToken)
    {
        _probe.Record(["token", text, cancellationToken]);

        return Task.CompletedTask;
    }

    [ConsoleSubCommand("value")]
    public ValueTask ValueAsync(int number)
    {
        _probe.Record(["value", number]);

        return ValueTask.CompletedTask;
    }
}
