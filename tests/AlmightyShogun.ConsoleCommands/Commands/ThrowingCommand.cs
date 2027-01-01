namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("boom")]
public sealed class ThrowingCommand
{
    public async Task ExecuteAsync()
    {
        await Task.Yield();

        throw new InvalidOperationException("Boom");
    }
}
