namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("quote", ArgumentParsing = ArgumentParsingMode.Quotes)]
public sealed class QuotedEchoCommand
{
    private readonly CommandProbe _probe;

    public QuotedEchoCommand(CommandProbe probe)
    {
        _probe = probe;
    }

    public Task ExecuteAsync(params string[] words)
    {
        _probe.Record([.. words]);

        return Task.CompletedTask;
    }
}
