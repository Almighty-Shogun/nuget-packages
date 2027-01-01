namespace AlmightyShogun.ConsoleCommands.Tests;

public sealed class ConsoleCommandTests
{
    [Fact]
    public void Constructor_WhenCreated_KeepsTheNameDescriptionAndAliases()
    {
        ConsoleCommand command = new("status", "Shows the status", ["st"], "", null);

        Assert.Equal("status", command.Name);
        Assert.Equal("Shows the status", command.Description);
        Assert.Equal(["st"], command.Aliases);
    }

    [Theory]
    [InlineData("", "status")]
    [InlineData("  ", "status")]
    [InlineData("<count:Int32>", "status <count:Int32>")]
    public void Constructor_WhenGivenAUsage_PrefixesItWithTheName(string usage, string expected)
    {
        ConsoleCommand command = new("status", null, [], usage, null);

        Assert.Equal(expected, command.Usage);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData(" ", null)]
    [InlineData("3", "status 3")]
    public void Constructor_WhenGivenAnExample_PrefixesItWithTheNameOrLeavesItNull(string? example, string? expected)
    {
        ConsoleCommand command = new("status", null, [], "", example);

        Assert.Equal(expected, command.Example);
    }

    [Fact]
    public void Constructor_WhenNoSubCommandsAreGiven_HasAnEmptyList()
    {
        ConsoleCommand command = new("status", null, [], "", null);

        Assert.Empty(command.SubCommands);
    }

    [Fact]
    public void Constructor_WhenGivenSubCommands_KeepsThemInOrder()
    {
        ConsoleSubCommand first = new("status", "all", null, [], "", null);
        ConsoleSubCommand second = new("status", "map", null, [], "", null);

        ConsoleCommand command = new("status", null, [], "", null, [first, second]);

        Assert.Equal([first, second], command.SubCommands);
    }
}
