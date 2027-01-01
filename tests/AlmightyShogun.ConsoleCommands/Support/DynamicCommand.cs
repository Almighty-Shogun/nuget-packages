namespace AlmightyShogun.ConsoleCommands.Tests;

public sealed record DynamicCommand(string TypeName, string Name)
{
    public bool IsGeneric { get; init; }

    public bool IsAbstract { get; init; }

    public object[]? Example { get; init; }

    public bool SkipRegistration { get; init; }

    public string[] Aliases { get; init; } = [];

    public bool DeclaresNullExample { get; init; }

    public DynamicParameter[] Parameters { get; init; } = [];

    public ArgumentParsingMode ArgumentParsing { get; init; } = ArgumentParsingMode.Spaces;
}
