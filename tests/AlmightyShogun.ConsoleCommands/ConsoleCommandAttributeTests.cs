namespace AlmightyShogun.ConsoleCommands.Tests;

public sealed class ConsoleCommandAttributeTests
{
    [Fact]
    public void Constructor_WhenOnlyTheNameIsGiven_UsesTheDefaults()
    {
        ConsoleCommandAttribute attribute = new("status");

        Assert.Equal("status", attribute.Name);
        Assert.Null(attribute.Description);
        Assert.False(attribute.IgnoreExtraArgs);
        Assert.Equal(ArgumentParsingMode.Spaces, attribute.ArgumentParsing);
    }

    [Fact]
    public void Constructor_WhenEveryValueIsGiven_KeepsThem()
    {
        ConsoleCommandAttribute attribute = new("status", "Shows the status", true) { ArgumentParsing = ArgumentParsingMode.Quotes };

        Assert.Equal("Shows the status", attribute.Description);
        Assert.True(attribute.IgnoreExtraArgs);
        Assert.Equal(ArgumentParsingMode.Quotes, attribute.ArgumentParsing);
    }

    [Fact]
    public void Constructor_WhenTheNameIsNull_ThrowsArgumentNullException()
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() => new ConsoleCommandAttribute(null!));

        Assert.Equal("name", exception.ParamName);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t")]
    public void Constructor_WhenTheNameIsBlank_ThrowsArgumentException(string name)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(() => new ConsoleCommandAttribute(name));

        Assert.Equal("name", exception.ParamName);
    }

    [Theory]
    [InlineData("two words")]
    [InlineData("tab\tbed")]
    [InlineData("trailing ")]
    [InlineData(" leading")]
    public void Constructor_WhenTheNameContainsWhitespace_ThrowsArgumentException(string name)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(() => new ConsoleCommandAttribute(name));

        Assert.Equal("name", exception.ParamName);
        Assert.StartsWith("Command name must not contain whitespace.", exception.Message);
    }
}
