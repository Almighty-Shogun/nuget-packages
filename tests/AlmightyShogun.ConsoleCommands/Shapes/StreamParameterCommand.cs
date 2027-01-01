namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("stream")]
public sealed class StreamParameterCommand
{
    public Task ExecuteAsync(Stream stream) => Task.CompletedTask;
}
