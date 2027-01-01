namespace AlmightyShogun.ConsoleCommands.Tests;

[ConsoleCommand("duplicatename")]
public sealed class DuplicateSubCommandNameCommand
{
    [ConsoleSubCommand("map")]
    public Task MapAsync() => Task.CompletedTask;

    [ConsoleSubCommand("MAP")]
    public Task OtherMapAsync() => Task.CompletedTask;
}
