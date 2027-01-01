namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("span")]
public sealed class SpanParameterCommand
{
    public Task ExecuteAsync(Span<int> values) => Task.CompletedTask;
}
