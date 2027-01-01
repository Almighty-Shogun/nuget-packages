using System.Reflection;

namespace AlmightyShogun.ConsoleCommands.Tests;

public sealed class ConsoleCommandDiscoveryTests
{
    [Fact]
    public void GetAllCommands_WhenCalledWithoutAssemblies_ScansTheCallingAssembly()
    {
        IReadOnlyList<ConsoleCommand> commands = ConsoleCommandDiscovery.GetAllCommands();

        ConsoleCommand command = Assert.Single(commands, candidate => candidate.Name is "discoverable");

        Assert.Equal("Found by scanning the test assembly", command.Description);
        Assert.Equal(["disc"], command.Aliases);
        Assert.Equal("discoverable <count:Int32>", command.Usage);
        Assert.Equal("discoverable 3", command.Example);
    }

    [Fact]
    public void GetAllCommands_WhenATypeIsAbstractOrAnOpenGeneric_SkipsIt()
    {
        IReadOnlyList<ConsoleCommand> commands = ConsoleCommandDiscovery.GetAllCommands();

        Assert.DoesNotContain(commands, command => command.Name is "abstract" or "generic");
    }

    [Fact]
    public void GetAllCommands_WhenEmittedAbstractAndGenericTypesAreScanned_SkipsThem()
    {
        IReadOnlyList<ConsoleCommand> commands = ConsoleCommandDiscovery.GetAllCommands([
            DynamicCommandAssembly.Create(
                new DynamicCommand("AbstractCommand", "abstract") { IsAbstract = true, Parameters = [new DynamicParameter("stream", typeof(Stream))] },
                new DynamicCommand("GenericCommand", "generic") { IsGeneric = true, Parameters = [new DynamicParameter("stream", typeof(Stream))] },
                new DynamicCommand("ConcreteCommand", "concrete")
            )
        ]);

        Assert.Equal(["concrete"], commands.Select(command => command.Name));
    }

    [Fact]
    public void GetAllCommands_WhenGivenAssemblies_DescribesEveryCommandInThem()
    {
        IReadOnlyList<ConsoleCommand> commands = ConsoleCommandDiscovery.GetAllCommands([
            DynamicCommandAssembly.Create(
                new DynamicCommand("FirstCommand", "first") { Aliases = ["f"] },
                new DynamicCommand("SecondCommand", "second") { Parameters = [new DynamicParameter("count", typeof(int))] }
            )
        ]);

        Assert.Equal(["first", "second"], commands.Select(command => command.Name).Order());
        Assert.Equal(["f"], commands.Single(command => command.Name is "first").Aliases);
        Assert.Equal("second <count:Int32>", commands.Single(command => command.Name is "second").Usage);
    }

    [Theory]
    [InlineData(typeof(Stream), false, "Stream")]
    [InlineData(typeof(Span<int>), false, "Span`1")]
    [InlineData(typeof(IEnumerable<string>), true, "IEnumerable`1")]
    public void GetAllCommands_WhenAParameterTypeCannotBeBound_ThrowsInvalidOperationException(Type parameterType, bool isParams, string typeName)
    {
        DynamicCommand command = new("UnbindableCommand", "unbindable") { Parameters = [new DynamicParameter("input", parameterType, isParams)] };

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => ConsoleCommandDiscovery.GetAllCommands([DynamicCommandAssembly.Create(command)])
        );

        Assert.Equal(
            $"UnbindableCommand.ExecuteAsync cannot declare the parameter 'input' of type {typeName}, because a console argument cannot be "
            + "converted to it.",
            exception.Message
        );
    }

    [Fact]
    public void GetAllCommands_WhenTheArgumentParsingModeIsUndefined_ThrowsInvalidOperationException()
    {
        DynamicCommand command = new("UndefinedModeCommand", "undefined") { ArgumentParsing = (ArgumentParsingMode)42 };

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => ConsoleCommandDiscovery.GetAllCommands([DynamicCommandAssembly.Create(command)])
        );

        Assert.Equal("UndefinedModeCommand declares the unknown argument parsing mode '42'.", exception.Message);
    }

    [Fact]
    public void GetAllCommands_WhenAnExampleCannotBeRepresented_ThrowsInvalidOperationException()
    {
        DynamicCommand command = new("SpacedExampleCommand", "spaced")
        {
            Example = ["two words"],
            Parameters = [new DynamicParameter("text", typeof(string))]
        };

        Assert.Throws<InvalidOperationException>(() => ConsoleCommandDiscovery.GetAllCommands([DynamicCommandAssembly.Create(command)]));
    }

    [Theory]
    [InlineData(typeof(TailCommand), "tail <first:String> <rest:Int32...>")]
    [InlineData(typeof(TokenCommand), "token <text:String>")]
    [InlineData(typeof(WaitingCommand), "wait <linked:Boolean>")]
    [InlineData(typeof(TypedCommand), "typed <count:Int32> <color:Color>")]
    [InlineData(typeof(ThrowingCommand), "boom")]
    public void Describe_WhenTheHandlerHasParameters_RendersTheUsageWithoutTheToken(Type commandType, string expected)
    {
        ConsoleCommand command = ConsoleCommandDiscovery.Describe(CommandMetadata.Describe(commandType));

        Assert.Equal(expected, command.Usage);
    }

    [Fact]
    public void Describe_WhenNoExampleIsDeclared_HasNoExample()
    {
        ConsoleCommand command = ConsoleCommandDiscovery.Describe(CommandMetadata.Describe(typeof(EchoCommand)));

        Assert.Null(command.Example);
        Assert.Equal(["e"], command.Aliases);
    }

    [Theory]
    [InlineData(ArgumentParsingMode.Spaces, new object[] { "production", true, 3 }, "deploy production True 3")]
    [InlineData(ArgumentParsingMode.Spaces, new object[] { 1.5 }, "deploy 1.5")]
    [InlineData(ArgumentParsingMode.Quotes, new object[] { "two words", "", "plain" }, "deploy \"two words\" \"\" plain")]
    [InlineData(ArgumentParsingMode.Quotes, new object[] { "tab\tbed" }, "deploy \"tab\tbed\"")]
    public void Describe_WhenTheExampleFitsTheParsingMode_FormatsIt(ArgumentParsingMode argumentParsing, object[] example, string expected)
    {
        ConsoleCommand command = DescribeDynamic(new DynamicCommand("DeployCommand", "deploy")
        {
            Example = example,
            ArgumentParsing = argumentParsing
        });

        Assert.Equal(expected, command.Example);
    }

    [Theory]
    [InlineData("")]
    [InlineData("two words")]
    [InlineData("tab\tbed")]
    public void Describe_WhenASpacesExampleArgumentIsEmptyOrHasWhitespace_ThrowsInvalidOperationException(string argument)
    {
        DynamicCommand command = new("DeployCommand", "deploy") { Example = ["ok", argument] };

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => DescribeDynamic(command));

        Assert.Equal(
            "DeployCommand declares an empty example argument or one containing whitespace, which Spaces parsing cannot represent.",
            exception.Message
        );
    }

    [Theory]
    [InlineData("say \"hi\"")]
    [InlineData("\"")]
    public void Describe_WhenAQuotesExampleArgumentContainsAQuote_ThrowsInvalidOperationException(string argument)
    {
        DynamicCommand command = new("DeployCommand", "deploy") { Example = [argument], ArgumentParsing = ArgumentParsingMode.Quotes };

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => DescribeDynamic(command));

        Assert.Equal("DeployCommand declares an example argument containing a quote, which Quotes parsing cannot represent.", exception.Message);
    }

    [Fact]
    public void Describe_WhenTheExampleIsNull_ThrowsArgumentNullExceptionForArgs()
    {
        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
            () => ConsoleCommandDiscovery.Describe(CommandMetadata.Describe(typeof(NullExampleCommand)))
        );

        Assert.Equal("args", exception.ParamName);
    }

    [Fact]
    public void Describe_WhenTheCommandHasSubCommands_DescribesEachWithItsUsageAndExample()
    {
        ConsoleCommand command = ConsoleCommandDiscovery.Describe(CommandMetadata.Describe(typeof(UnlockCommand)));

        Assert.Equal("unlock <words:String...>", command.Usage);
        Assert.Equal(["all", "map"], command.SubCommands.Select(subCommand => subCommand.Name));

        ConsoleSubCommand all = command.SubCommands[0];
        ConsoleSubCommand map = command.SubCommands[1];

        Assert.Null(all.Description);
        Assert.Empty(all.Aliases);
        Assert.Equal("unlock all", all.Usage);
        Assert.Null(all.Example);

        Assert.Equal("Unlocks a map", map.Description);
        Assert.Equal(["m"], map.Aliases);
        Assert.Equal("unlock map <uid:UInt32>", map.Usage);
        Assert.Equal("unlock map 5", map.Example);
    }

    [Theory]
    [InlineData("tag", "profile tag <name:String> <values:Int32...>")]
    [InlineData("token", "profile token <text:String>")]
    [InlineData("level", "profile level <level:Int32> <bonus:Int32>")]
    [InlineData("paint", "profile paint <color:Color>")]
    public void Describe_WhenASubCommandHasParameters_RendersItsUsageWithoutTheToken(string name, string expected)
    {
        ConsoleCommand command = ConsoleCommandDiscovery.Describe(CommandMetadata.Describe(typeof(ProfileCommand)));

        Assert.Equal(expected, command.SubCommands.Single(subCommand => subCommand.Name == name).Usage);
    }

    [Fact]
    public void Describe_WhenAQuotesSubCommandExampleHasWhitespace_QuotesIt()
    {
        ConsoleCommand command = ConsoleCommandDiscovery.Describe(CommandMetadata.Describe(typeof(SayCommand)));

        Assert.Equal("say map \"two words\"", Assert.Single(command.SubCommands).Example);
    }

    [Fact]
    public void Describe_WhenTheCommandHasNoExecuteAsync_UsesTheNameAsItsUsageAndHasNoExample()
    {
        ConsoleCommand command = ConsoleCommandDiscovery.Describe(CommandMetadata.Describe(typeof(DoorCommand)));

        Assert.Equal("door", command.Usage);
        Assert.Null(command.Example);
        Assert.Equal(["close", "open"], command.SubCommands.Select(subCommand => subCommand.Name));
    }

    [Fact]
    public void Describe_WhenTheCommandHasNoSubCommands_HasAnEmptyList()
    {
        ConsoleCommand command = ConsoleCommandDiscovery.Describe(CommandMetadata.Describe(typeof(EchoCommand)));

        Assert.Empty(command.SubCommands);
    }

    [Fact]
    public void GetAllCommands_WhenACommandHasSubCommands_ListsThemSortedByNameIgnoringCase()
    {
        IReadOnlyList<ConsoleCommand> commands = ConsoleCommandDiscovery.GetAllCommands([
            DynamicCommandAssembly.Create(new DynamicCommand("GateCommand", "gate")
            {
                HasHandler = false,
                SubCommands =
                [
                    new DynamicSubCommand("GammaAsync", "gamma"),
                    new DynamicSubCommand("BetaAsync", "Beta"),
                    new DynamicSubCommand("AlphaAsync", "alpha")
                ]
            })
        ]);

        Assert.Equal(["alpha", "Beta", "gamma"], Assert.Single(commands).SubCommands.Select(subCommand => subCommand.Name));
    }

    [Fact]
    public void GetAllCommands_WhenACommandHasOnlySubCommands_DescribesThem()
    {
        IReadOnlyList<ConsoleCommand> commands = ConsoleCommandDiscovery.GetAllCommands([
            DynamicCommandAssembly.Create(new DynamicCommand("GateCommand", "gate")
            {
                HasHandler = false,
                SubCommands =
                [
                    new DynamicSubCommand("OpenAsync", "open")
                    {
                        Description = "Opens the gate",
                        Aliases = ["o"],
                        Example = [3],
                        Parameters = [new DynamicParameter("count", typeof(int))]
                    }
                ]
            })
        ]);

        ConsoleCommand command = Assert.Single(commands);
        ConsoleSubCommand subCommand = Assert.Single(command.SubCommands);

        Assert.Equal("gate", command.Usage);
        Assert.Equal("open", subCommand.Name);
        Assert.Equal("Opens the gate", subCommand.Description);
        Assert.Equal(["o"], subCommand.Aliases);
        Assert.Equal("gate open <count:Int32>", subCommand.Usage);
        Assert.Equal("gate open 3", subCommand.Example);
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
    public void GetAllCommands_WhenASubCommandShapeIsInvalid_ThrowsInvalidOperationException(string typeName, string expected)
    {
        Assembly assembly = DynamicCommandAssembly.Create(InvalidSubCommandShapes.Create(typeName));

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => ConsoleCommandDiscovery.GetAllCommands([assembly]));

        Assert.Equal(expected, exception.Message);
    }

    private static ConsoleCommand DescribeDynamic(DynamicCommand command)
        => ConsoleCommandDiscovery.Describe(CommandMetadata.Describe(DynamicCommandAssembly.CreateType(command)));
}
