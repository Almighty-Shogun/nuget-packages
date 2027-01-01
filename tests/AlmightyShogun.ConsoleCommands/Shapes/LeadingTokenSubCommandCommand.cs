namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("leadingtokensub")]
public sealed class LeadingTokenSubCommandCommand
{
    [ConsoleSubCommand("run")]
    public Task RunAsync(CancellationToken cancellationToken, int number) => Task.CompletedTask;
}
