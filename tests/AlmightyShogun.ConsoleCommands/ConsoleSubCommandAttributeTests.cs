namespace AlmightyShogun.ConsoleCommands.Tests;

public sealed class ConsoleSubCommandAttributeTests
{
    [Fact]
    public void Constructor_WhenOnlyTheNameIsGiven_UsesTheDefaults()
    {
        ConsoleSubCommandAttribute attribute = new("map");

        Assert.Equal("map", attribute.Name);
        Assert.Null(attribute.Description);
        Assert.False(attribute.IgnoreExtraArgs);
    }

    [Fact]
    public void Constructor_WhenEveryValueIsGiven_KeepsThem()
    {
        ConsoleSubCommandAttribute attribute = new("map", "Unlocks a map", true);

        Assert.Equal("map", attribute.Name);
        Assert.Equal("Unlocks a map", attribute.Description);
        Assert.True(attribute.IgnoreExtraArgs);
    }

    [Fact]
    public void Constructor_WhenTheNameIsNull_ThrowsArgumentNullException()
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() => new ConsoleSubCommandAttribute(null!));

        Assert.Equal("name", exception.ParamName);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t")]
    public void Constructor_WhenTheNameIsBlank_ThrowsArgumentException(string name)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(() => new ConsoleSubCommandAttribute(name));

        Assert.Equal("name", exception.ParamName);
    }

    [Theory]
    [InlineData("two words")]
    [InlineData("tab\tbed")]
    [InlineData("trailing ")]
    [InlineData(" leading")]
    public void Constructor_WhenTheNameContainsWhitespace_ThrowsArgumentException(string name)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(() => new ConsoleSubCommandAttribute(name));

        Assert.Equal("name", exception.ParamName);
        Assert.StartsWith("Sub-command name must not contain whitespace.", exception.Message);
    }
}
