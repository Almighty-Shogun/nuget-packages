using AlmightyShogun.Utils;

namespace AlmightyShogun.ConsoleCommands.Tests;

[SkipAutoRegistration]
[ConsoleCommand("skipped")]
public sealed class SkippedCommand : ConsoleCommandBase
{
    public Task ExecuteAsync() => Task.CompletedTask;
}
