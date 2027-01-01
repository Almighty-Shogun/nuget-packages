using System.Reflection;

namespace AlmightyShogun.ConsoleCommands.Tests;

public sealed class AliasAttributeTests
{
    [Fact]
    public void Constructor_WhenTheAliasesAreValid_KeepsThemInOrder()
    {
        AliasAttribute attribute = new("st", "stat");

        Assert.Equal(["st", "stat"], attribute.Aliases);
    }

    [Fact]
    public void Constructor_WhenNoAliasIsGiven_HasNone()
    {
        Assert.Empty(new AliasAttribute().Aliases);
    }

    [Fact]
    public void Constructor_WhenTheArrayIsNull_ThrowsArgumentNullException()
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() => new AliasAttribute(null!));

        Assert.Equal("aliases", exception.ParamName);
    }

    [Fact]
    public void Constructor_WhenAnAliasIsNull_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() => new AliasAttribute("st", null!));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Constructor_WhenAnAliasIsBlank_ThrowsArgumentException(string alias)
    {
        Assert.Throws<ArgumentException>(() => new AliasAttribute("st", alias));
    }

    [Theory]
    [InlineData("two words")]
    [InlineData("tab\tbed")]
    public void Constructor_WhenAnAliasContainsWhitespace_ThrowsArgumentException(string alias)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(() => new AliasAttribute(alias));

        Assert.Equal("aliases", exception.ParamName);
        Assert.StartsWith("Alias must not contain whitespace.", exception.Message);
    }

    [Theory]
    [InlineData("st", "st")]
    [InlineData("st", "ST")]
    public void Constructor_WhenAnAliasIsDeclaredTwice_ThrowsArgumentException(string first, string second)
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(() => new AliasAttribute(first, second));

        Assert.Equal("aliases", exception.ParamName);
        Assert.StartsWith($"Alias '{second}' is declared more than once.", exception.Message);
    }

    [Fact]
    public void AttributeUsage_WhenRead_AllowsClassesAndMethods()
    {
        AttributeUsageAttribute usage = typeof(AliasAttribute).GetCustomAttribute<AttributeUsageAttribute>()!;

        Assert.Equal(AttributeTargets.Class | AttributeTargets.Method, usage.ValidOn);
    }

    [Fact]
    public void Constructor_WhenDeclaredOnASubCommandMethod_KeepsItsAliases()
    {
        MethodInfo method = typeof(UnlockCommand).GetMethod(nameof(UnlockCommand.UnlockMapAsync))!;

        Assert.Equal(["m"], method.GetCustomAttribute<AliasAttribute>()!.Aliases);
    }
}
