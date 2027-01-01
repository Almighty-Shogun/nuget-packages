namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("streamsub")]
public sealed class StreamSubCommandCommand
{
    [ConsoleSubCommand("run")]
    public Task RunAsync(Stream stream) => Task.CompletedTask;
}
