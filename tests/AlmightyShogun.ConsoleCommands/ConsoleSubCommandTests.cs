namespace AlmightyShogun.ConsoleCommands.Tests;

public sealed class ConsoleSubCommandTests
{
    [Fact]
    public void Constructor_WhenCreated_KeepsTheNameDescriptionAndAliases()
    {
        ConsoleSubCommand subCommand = new("unlock", "map", "Unlocks a map", ["m"], "", null);

        Assert.Equal("map", subCommand.Name);
        Assert.Equal("Unlocks a map", subCommand.Description);
        Assert.Equal(["m"], subCommand.Aliases);
    }

    [Theory]
    [InlineData("", "unlock map")]
    [InlineData("  ", "unlock map")]
    [InlineData("<uid:UInt32>", "unlock map <uid:UInt32>")]
    public void Constructor_WhenGivenAUsage_PrefixesItWithTheCommandAndSubCommandName(string usage, string expected)
    {
        ConsoleSubCommand subCommand = new("unlock", "map", null, [], usage, null);

        Assert.Equal(expected, subCommand.Usage);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData(" ", null)]
    [InlineData("5", "unlock map 5")]
    public void Constructor_WhenGivenAnExample_PrefixesItWithTheCommandAndSubCommandNameOrLeavesItNull(string? example, string? expected)
    {
        ConsoleSubCommand subCommand = new("unlock", "map", null, [], "", example);

        Assert.Equal(expected, subCommand.Example);
    }
}
