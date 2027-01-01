namespace AlmightyShogun.ConsoleCommands.Tests;

public abstract class HeroCommandBase
{
    [Alias("l")]
    [Example(5)]
    [ConsoleSubCommand("level", "Sets the level")]
    public virtual Task SetLevelAsync(int level) => Task.CompletedTask;
}
