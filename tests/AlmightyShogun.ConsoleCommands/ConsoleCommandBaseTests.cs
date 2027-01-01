using System.Reflection;

namespace AlmightyShogun.ConsoleCommands.Tests;

public sealed class ConsoleCommandBaseTests
{
    [Fact]
    public void Constructor_WhenTheCommandIsValid_ExposesItsNameDescriptionAndAliases()
    {
        IConsoleCommand command = new DiscoverableCommand();

        Assert.Equal("discoverable", command.Name);
        Assert.Equal("Found by scanning the test assembly", command.Description);
        Assert.Equal(["disc"], command.Aliases);
    }

    [Theory]
    [InlineData(typeof(Stream), false, "Stream")]
    [InlineData(typeof(Span<int>), false, "Span`1")]
    [InlineData(typeof(IEnumerable<string>), true, "IEnumerable`1")]
    public void Constructor_WhenAParameterTypeCannotBeBound_ThrowsInvalidOperationException(Type parameterType, bool isParams, string typeName)
    {
        Type commandType = DynamicCommandAssembly.CreateType(new DynamicCommand("UnbindableCommand", "unbindable")
        {
            Parameters = [new DynamicParameter("input", parameterType, isParams)]
        });

        InvalidOperationException exception = AssertConstructionFails(commandType);

        Assert.Equal(
            $"UnbindableCommand.ExecuteAsync cannot declare the parameter 'input' of type {typeName}, because a console argument cannot be "
            + "converted to it.",
            exception.Message
        );
    }

    [Fact]
    public void Constructor_WhenTheArgumentParsingModeIsUndefined_ThrowsInvalidOperationException()
    {
        Type commandType = DynamicCommandAssembly.CreateType(new DynamicCommand("UndefinedModeCommand", "undefined")
        {
            ArgumentParsing = (ArgumentParsingMode)42
        });

        InvalidOperationException exception = AssertConstructionFails(commandType);

        Assert.Equal("UndefinedModeCommand declares the unknown argument parsing mode '42'.", exception.Message);
    }

    [Fact]
    public void Constructor_WhenTheNameAndAnAliasCollide_ThrowsInvalidOperationException()
    {
        Type commandType = DynamicCommandAssembly.CreateType(new DynamicCommand("CollidingCommand", "status") { Aliases = ["STATUS"] });

        InvalidOperationException exception = AssertConstructionFails(commandType);

        Assert.Equal("CollidingCommand declares the command name or alias 'STATUS' more than once.", exception.Message);
    }

    [Fact]
    public void Constructor_WhenTheCommandHasOnlySubCommands_ExposesItsName()
    {
        Type commandType = DynamicCommandAssembly.CreateType(new DynamicCommand("GateCommand", "gate")
        {
            HasHandler = false,
            Aliases = ["g"],
            SubCommands = [new DynamicSubCommand("OpenAsync", "open")]
        });

        IConsoleCommand command = Assert.IsAssignableFrom<IConsoleCommand>(Activator.CreateInstance(commandType));

        Assert.Equal("gate", command.Name);
        Assert.Equal(["g"], command.Aliases);
    }

    [Theory]
    [InlineData(
        "EmptyCommand",
        "EmptyCommand must define a public instance method named ExecuteAsync or a method with ConsoleSubCommandAttribute."
    )]
    [InlineData("RepeatedNameCommand", "RepeatedNameCommand.MapAsync declares the sub-command name or alias 'MAP' more than once.")]
    [InlineData(
        "UnbindableCommand",
        "UnbindableCommand.MapAsync cannot declare the parameter 'stream' of type Stream, because a console argument cannot be "
        + "converted to it."
    )]
    [InlineData(
        "SpacedExampleCommand",
        "SpacedExampleCommand.MapAsync declares an empty example argument or one containing whitespace, which Spaces parsing cannot "
        + "represent."
    )]
    [InlineData(
        "ClassExampleCommand",
        "ClassExampleCommand declares ExampleAttribute on the class without an ExecuteAsync method for it to match. Declare examples on "
        + "the sub-command methods instead."
    )]
    public void Constructor_WhenASubCommandShapeIsInvalid_ThrowsInvalidOperationException(string typeName, string expected)
    {
        Type commandType = DynamicCommandAssembly.CreateType(InvalidSubCommandShapes.Create(typeName));

        InvalidOperationException exception = AssertConstructionFails(commandType);

        Assert.Equal(expected, exception.Message);
    }

    private static InvalidOperationException AssertConstructionFails(Type commandType)
    {
        TargetInvocationException exception = Assert.Throws<TargetInvocationException>(() => Activator.CreateInstance(commandType));

        return Assert.IsType<InvalidOperationException>(exception.InnerException);
    }
}
