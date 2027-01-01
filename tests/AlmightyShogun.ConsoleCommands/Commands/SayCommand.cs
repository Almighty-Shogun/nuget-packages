namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("say", ArgumentParsing = ArgumentParsingMode.Quotes)]
public sealed class SayCommand
{
    private readonly CommandProbe _probe;

    public SayCommand(CommandProbe probe)
    {
        _probe = probe;
    }

    public Task ExecuteAsync(params string[] words)
    {
        _probe.Record(["say", .. words]);

        return Task.CompletedTask;
    }

    [Example("two words")]
    [ConsoleSubCommand("map")]
    public Task MapAsync(params string[] words)
    {
        _probe.Record(["map", .. words]);

        return Task.CompletedTask;
    }
}
