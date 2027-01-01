using System.Reflection;
using System.Globalization;

namespace AlmightyShogun.ConsoleCommands.Tests;

public sealed class ExampleAttributeTests
{
    [Fact]
    public void Constructor_WhenTheArrayIsNull_ThrowsArgumentNullException()
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(() => new ExampleAttribute(null!));

        Assert.Equal("args", exception.ParamName);
    }

    [Fact]
    public void Constructor_WhenTheValuesAreMixed_FormatsEachAndJoinsThemWithSpaces()
    {
        ExampleAttribute attribute = new("production", true, 3, null!, Color.Green);

        Assert.Equal(["production", "True", "3", "", "Green"], attribute.Arguments);
        Assert.Equal("production True 3  Green", attribute.Example);
    }

    [Fact]
    public void Constructor_WhenTheCurrentCultureUsesADecimalComma_FormatsWithTheInvariantCulture()
    {
        CultureInfo previous = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("nl-NL");

            ExampleAttribute attribute = new(1.5, 2.25m, new DateTime(2024, 2, 29));

            Assert.Equal(["1.5", "2.25", "02/29/2024 00:00:00"], attribute.Arguments);
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Constructor_WhenNoValueIsGiven_HasAnEmptyExample()
    {
        ExampleAttribute attribute = new();

        Assert.Empty(attribute.Arguments);
        Assert.Equal(string.Empty, attribute.Example);
    }

    [Fact]
    public void AttributeUsage_WhenRead_AllowsClassesAndMethods()
    {
        AttributeUsageAttribute usage = typeof(ExampleAttribute).GetCustomAttribute<AttributeUsageAttribute>()!;

        Assert.Equal(AttributeTargets.Class | AttributeTargets.Method, usage.ValidOn);
    }

    [Fact]
    public void Constructor_WhenDeclaredOnASubCommandMethod_KeepsItsExample()
    {
        MethodInfo method = typeof(UnlockCommand).GetMethod(nameof(UnlockCommand.UnlockMapAsync))!;

        Assert.Equal("5", method.GetCustomAttribute<ExampleAttribute>()!.Example);
    }
}
