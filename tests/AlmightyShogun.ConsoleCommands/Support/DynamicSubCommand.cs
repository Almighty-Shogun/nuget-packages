namespace AlmightyShogun.ConsoleCommands.Tests;

public sealed record DynamicSubCommand(string MethodName, string Name)
{
    public object[]? Example { get; init; }

    public string? Description { get; init; }

    public string[] Aliases { get; init; } = [];

    public DynamicParameter[] Parameters { get; init; } = [];
}
