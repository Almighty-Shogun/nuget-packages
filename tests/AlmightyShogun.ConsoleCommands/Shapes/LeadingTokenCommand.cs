namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("leadingtoken")]
public sealed class LeadingTokenCommand
{
    public Task ExecuteAsync(CancellationToken cancellationToken, int number) => Task.CompletedTask;
}
