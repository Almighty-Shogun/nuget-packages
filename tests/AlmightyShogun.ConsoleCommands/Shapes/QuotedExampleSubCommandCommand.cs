namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("quotedexample", ArgumentParsing = ArgumentParsingMode.Quotes)]
public sealed class QuotedExampleSubCommandCommand
{
    [Example("say \"hi\"")]
    [ConsoleSubCommand("run")]
    public Task RunAsync(string text) => Task.CompletedTask;
}
