namespace AlmightyShogun.ConsoleCommands.Tests;

[Example(3)]
[Alias("disc")]
[ConsoleCommand("discoverable", "Found by scanning the test assembly")]
public sealed class DiscoverableCommand : ConsoleCommandBase
{
    public Task ExecuteAsync(int count) => Task.CompletedTask;
}
