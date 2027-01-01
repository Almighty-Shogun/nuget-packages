using System.Reflection;

namespace AlmightyShogun.ConsoleCommands.Tests;

public sealed class CommandMetadataTests
{
    [Theory]
    [InlineData(typeof(UnattributedCommand), "UnattributedCommand must define ConsoleCommandAttribute on the class.")]
    [InlineData(typeof(UndefinedParsingCommand), "UndefinedParsingCommand declares the unknown argument parsing mode '99'.")]
    [InlineData(typeof(RepeatedAliasCommand), "RepeatedAliasCommand declares the command name or alias 'REPEAT' more than once.")]
    [InlineData(
        typeof(MissingHandlerCommand),
        "MissingHandlerCommand must define a public instance method named ExecuteAsync or a method with ConsoleSubCommandAttribute."
    )]
    [InlineData(typeof(OverloadedHandlerCommand), "OverloadedHandlerCommand must define exactly one public instance method named ExecuteAsync.")]
    [InlineData(typeof(PrivateHandlerSubCommandCommand), "PrivateHandlerSubCommandCommand.ExecuteAsync must be a public instance method.")]
    [InlineData(typeof(StaticHandlerSubCommandCommand), "StaticHandlerSubCommandCommand.ExecuteAsync must be a public instance method.")]
    [InlineData(typeof(ProtectedBaseHandlerCommand), "ProtectedBaseHandlerCommand.ExecuteAsync must be a public instance method.")]
    [InlineData(
        typeof(ValueReturningCommand),
        "ValueReturningCommand.ExecuteAsync must return Task or ValueTask. A command is only ever invoked by someone typing it at the "
        + "prompt, so there is nowhere for a return value to go."
    )]
    [InlineData(typeof(GenericHandlerCommand), "GenericHandlerCommand.ExecuteAsync must not be generic.")]
    [InlineData(typeof(RefParameterCommand), "RefParameterCommand.ExecuteAsync cannot declare ref, out, or in parameters.")]
    [InlineData(typeof(LeadingTokenCommand), "LeadingTokenCommand.ExecuteAsync may only declare CancellationToken as its final parameter.")]
    [InlineData(typeof(ArrayParameterCommand), "ArrayParameterCommand.ExecuteAsync cannot declare array parameters unless they use params.")]
    [InlineData(
        typeof(EnumerableParamsCommand),
        "EnumerableParamsCommand.ExecuteAsync cannot declare the parameter 'names' of type IEnumerable`1, because a console argument "
        + "cannot be converted to it."
    )]
    [InlineData(
        typeof(SpanParameterCommand),
        "SpanParameterCommand.ExecuteAsync cannot declare the parameter 'values' of type Span`1, because a console argument cannot be "
        + "converted to it."
    )]
    [InlineData(
        typeof(StreamParameterCommand),
        "StreamParameterCommand.ExecuteAsync cannot declare the parameter 'stream' of type Stream, because a console argument cannot be "
        + "converted to it."
    )]
    public void TryDescribe_WhenTheCommandShapeIsInvalid_ReturnsTheError(Type commandType, string expectedError)
    {
        bool described = CommandMetadata.TryDescribe(commandType, out ConsoleCommandDescriptor? descriptor, out string? error);

        Assert.False(described);
        Assert.Null(descriptor);
        Assert.Equal(expectedError, error);
    }

    [Theory]
    [InlineData(typeof(UndefinedParsingCommand))]
    [InlineData(typeof(StreamParameterCommand))]
    [InlineData(typeof(UnattributedCommand))]
    public void Describe_WhenTheCommandShapeIsInvalid_ThrowsInvalidOperationExceptionWithTheError(Type commandType)
    {
        CommandMetadata.TryDescribe(commandType, out _, out string? error);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => CommandMetadata.Describe(commandType));

        Assert.Equal(error, exception.Message);
    }

    [Fact]
    public void TryDescribe_WhenTheCommandIsValid_DescribesItsAttributesAndHandler()
    {
        bool described = CommandMetadata.TryDescribe(typeof(TypedCommand), out ConsoleCommandDescriptor? descriptor, out string? error);

        Assert.True(described);
        Assert.Null(error);
        Assert.Equal("typed", descriptor!.Name);
        Assert.Equal("Takes a count and a color", descriptor.Description);
        Assert.Empty(descriptor.Aliases);
        Assert.Equal(typeof(TypedCommand), descriptor.ImplementationType);
        Assert.Equal(typeof(TypedCommand).GetMethod(nameof(TypedCommand.ExecuteAsync)), descriptor.HandlerMethod);
        Assert.Equal(ArgumentParsingMode.Spaces, descriptor.ArgumentParsing);
        Assert.False(descriptor.IgnoreExtraArgs);
    }

    [Theory]
    [InlineData(typeof(EchoCommand), new[] { "e" }, ArgumentParsingMode.Spaces, false)]
    [InlineData(typeof(QuotedEchoCommand), new string[0], ArgumentParsingMode.Quotes, false)]
    [InlineData(typeof(LenientCommand), new string[0], ArgumentParsingMode.Spaces, true)]
    public void TryDescribe_WhenTheCommandIsValid_KeepsItsAliasesParsingModeAndExtraArgumentsSetting(
        Type commandType,
        string[] aliases,
        ArgumentParsingMode argumentParsing,
        bool ignoreExtraArgs
    )
    {
        ConsoleCommandDescriptor descriptor = CommandMetadata.Describe(commandType);

        Assert.Equal(aliases, descriptor.Aliases);
        Assert.Equal(argumentParsing, descriptor.ArgumentParsing);
        Assert.Equal(ignoreExtraArgs, descriptor.IgnoreExtraArgs);
    }

    [Theory]
    [InlineData(typeof(TokenCommand))]
    [InlineData(typeof(WaitingCommand))]
    [InlineData(typeof(TailCommand))]
    [InlineData(typeof(ValueTaskCommand))]
    [InlineData(typeof(ThrowingCommand))]
    public void TryDescribe_WhenTheHandlerEndsInATokenOrParamsOrReturnsValueTask_AcceptsIt(Type commandType)
    {
        Assert.True(CommandMetadata.TryDescribe(commandType, out _, out string? error), error);
    }

    [Theory]
    [InlineData(nameof(BinderSignatures.Empty), 0)]
    [InlineData(nameof(BinderSignatures.Pair), 2)]
    [InlineData(nameof(BinderSignatures.Tail), 2)]
    public void GetArgumentParameters_WhenNoTokenIsDeclared_ReturnsEveryParameter(string methodName, int expected)
    {
        Assert.Equal(expected, CommandMetadata.GetArgumentParameters(BinderSignatures.Of(methodName)).Length);
    }

    [Fact]
    public void GetArgumentParameters_WhenTheLastParameterIsAToken_LeavesItOut()
    {
        ParameterInfo[] parameters = typeof(TokenCommand).GetMethod(nameof(TokenCommand.ExecuteAsync))!.GetParameters();

        ParameterInfo parameter = Assert.Single(CommandMetadata.GetArgumentParameters(parameters));

        Assert.Equal("text", parameter.Name);
    }

    [Theory]
    [InlineData(typeof(Task), true)]
    [InlineData(typeof(ValueTask), true)]
    [InlineData(typeof(Task<int>), false)]
    [InlineData(typeof(ValueTask<int>), false)]
    [InlineData(typeof(void), false)]
    [InlineData(typeof(int), false)]
    public void IsAwaitableReturn_WhenGivenAReturnType_AcceptsOnlyTaskAndValueTask(Type returnType, bool expected)
    {
        Assert.Equal(expected, CommandMetadata.IsAwaitableReturn(returnType));
    }

    [Theory]
    [InlineData(
        typeof(RepeatedSubCommandAliasCommand),
        "RepeatedSubCommandAliasCommand.MapAsync declares the sub-command name or alias 'MAP' more than once."
    )]
    [InlineData(typeof(PrivateSubCommandCommand), "PrivateSubCommandCommand.HiddenAsync must be public to be a sub-command.")]
    [InlineData(typeof(StaticSubCommandCommand), "StaticSubCommandCommand.SharedAsync must be an instance method to be a sub-command.")]
    [InlineData(typeof(PrivateBaseSubCommandCommand), "PrivateBaseSubCommandCommand.HiddenAsync must be public to be a sub-command.")]
    [InlineData(
        typeof(StaticBaseSubCommandCommand),
        "StaticBaseSubCommandCommand.SharedAsync must be an instance method to be a sub-command."
    )]
    [InlineData(
        typeof(ValueReturningSubCommandCommand),
        "ValueReturningSubCommandCommand.CountAsync must return Task or ValueTask to be a sub-command."
    )]
    [InlineData(typeof(VoidSubCommandCommand), "VoidSubCommandCommand.Run must return Task or ValueTask to be a sub-command.")]
    [InlineData(
        typeof(HandlerSubCommandCommand),
        "HandlerSubCommandCommand.ExecuteAsync cannot be a sub-command, because ExecuteAsync is the command's own handler."
    )]
    [InlineData(
        typeof(StrayAliasCommand),
        "StrayAliasCommand.HelperAsync declares AliasAttribute or ExampleAttribute without ConsoleSubCommandAttribute."
    )]
    [InlineData(
        typeof(StrayExampleCommand),
        "StrayExampleCommand.HelperAsync declares AliasAttribute or ExampleAttribute without ConsoleSubCommandAttribute."
    )]
    [InlineData(
        typeof(ClassExampleSubCommandCommand),
        "ClassExampleSubCommandCommand declares ExampleAttribute on the class without an ExecuteAsync method for it to match. Declare "
        + "examples on the sub-command methods instead."
    )]
    [InlineData(typeof(GenericSubCommandCommand), "GenericSubCommandCommand.RunAsync must not be generic.")]
    [InlineData(typeof(RefSubCommandCommand), "RefSubCommandCommand.RunAsync cannot declare ref, out, or in parameters.")]
    [InlineData(
        typeof(LeadingTokenSubCommandCommand),
        "LeadingTokenSubCommandCommand.RunAsync may only declare CancellationToken as its final parameter."
    )]
    [InlineData(typeof(ArraySubCommandCommand), "ArraySubCommandCommand.RunAsync cannot declare array parameters unless they use params.")]
    [InlineData(
        typeof(StreamSubCommandCommand),
        "StreamSubCommandCommand.RunAsync cannot declare the parameter 'stream' of type Stream, because a console argument cannot be "
        + "converted to it."
    )]
    [InlineData(
        typeof(SpacedExampleSubCommandCommand),
        "SpacedExampleSubCommandCommand.RunAsync declares an empty example argument or one containing whitespace, which Spaces parsing "
        + "cannot represent."
    )]
    [InlineData(
        typeof(QuotedExampleSubCommandCommand),
        "QuotedExampleSubCommandCommand.RunAsync declares an example argument containing a quote, which Quotes parsing cannot represent."
    )]
    public void TryDescribe_WhenASubCommandShapeIsInvalid_ReturnsTheError(Type commandType, string expectedError)
    {
        bool described = CommandMetadata.TryDescribe(commandType, out ConsoleCommandDescriptor? descriptor, out string? error);

        Assert.False(described);
        Assert.Null(descriptor);
        Assert.Equal(expectedError, error);
    }

    [Theory]
    [InlineData(typeof(DuplicateSubCommandNameCommand), "MapAsync", "map", "OtherMapAsync", "MAP")]
    [InlineData(typeof(DuplicateSubCommandAliasCommand), "MapAsync", "m", "MineAsync", "M")]
    public void TryDescribe_WhenTwoSubCommandsClaimOneNameOrAlias_ReturnsTheErrorNamingBoth(
        Type commandType,
        string firstMethod,
        string firstName,
        string secondMethod,
        string secondName
    )
    {
        string typeName = commandType.Name;

        bool described = CommandMetadata.TryDescribe(commandType, out _, out string? error);

        // Reflection does not promise a method order, so either method may be the one found second.
        string[] expected =
        [
            $"{typeName}.{secondMethod} declares the sub-command name or alias '{secondName}', which {typeName}.{firstMethod} already declares.",
            $"{typeName}.{firstMethod} declares the sub-command name or alias '{firstName}', which {typeName}.{secondMethod} already declares."
        ];

        Assert.False(described);
        Assert.Contains(error, expected);
    }

    [Fact]
    public void TryDescribe_WhenASubCommandNameContainsWhitespace_ThrowsArgumentException()
    {
        ArgumentException exception = Assert.Throws<ArgumentException>(
            () => CommandMetadata.TryDescribe(typeof(SpacedSubCommandNameCommand), out _, out _)
        );

        Assert.Equal("name", exception.ParamName);
        Assert.StartsWith("Sub-command name must not contain whitespace.", exception.Message);
    }

    [Fact]
    public void TryDescribe_WhenTheClassHasSubCommands_DescribesEachSortedByName()
    {
        bool described = CommandMetadata.TryDescribe(typeof(UnlockCommand), out ConsoleCommandDescriptor? descriptor, out string? error);

        Assert.True(described, error);
        Assert.Equal(typeof(UnlockCommand).GetMethod(nameof(UnlockCommand.ExecuteAsync)), descriptor!.HandlerMethod);
        Assert.Equal(["all", "map"], descriptor.SubCommands.Select(subCommand => subCommand.Name));

        ConsoleSubCommandDescriptor all = descriptor.SubCommands[0];
        ConsoleSubCommandDescriptor map = descriptor.SubCommands[1];

        Assert.Null(all.Description);
        Assert.Empty(all.Aliases);
        Assert.Null(all.Example);
        Assert.Equal(typeof(UnlockCommand).GetMethod(nameof(UnlockCommand.UnlockAllAsync)), all.HandlerMethod);

        Assert.Equal("Unlocks a map", map.Description);
        Assert.Equal(["m"], map.Aliases);
        Assert.Equal("5", map.Example);
        Assert.False(map.IgnoreExtraArgs);
        Assert.Equal(typeof(UnlockCommand).GetMethod(nameof(UnlockCommand.UnlockMapAsync)), map.HandlerMethod);
    }

    [Fact]
    public void TryDescribe_WhenTheClassHasOnlySubCommands_HasNoHandlerMethod()
    {
        bool described = CommandMetadata.TryDescribe(typeof(DoorCommand), out ConsoleCommandDescriptor? descriptor, out string? error);

        Assert.True(described, error);
        Assert.Null(descriptor!.HandlerMethod);
        Assert.Null(descriptor.Example);
        Assert.Equal(["close", "open"], descriptor.SubCommands.Select(subCommand => subCommand.Name));
    }

    [Fact]
    public void TryDescribe_WhenAnOverrideDropsTheSubCommandAttributes_KeepsThoseOfTheBaseMethodOnce()
    {
        bool described = CommandMetadata.TryDescribe(typeof(HeroCommand), out ConsoleCommandDescriptor? descriptor, out string? error);

        Assert.True(described, error);

        ConsoleSubCommandDescriptor level = Assert.Single(descriptor!.SubCommands);

        Assert.Equal("level", level.Name);
        Assert.Equal("Sets the level", level.Description);
        Assert.Equal(["l"], level.Aliases);
        Assert.Equal("5", level.Example);
        Assert.Equal(typeof(HeroCommand), level.HandlerMethod.DeclaringType);
        Assert.Equal(typeof(HeroCommand).GetMethod(nameof(HeroCommand.ExecuteAsync)), descriptor.HandlerMethod);
    }

    [Fact]
    public void TryDescribe_WhenTheClassHasNoSubCommands_HasAnEmptyList()
    {
        Assert.Empty(CommandMetadata.Describe(typeof(EchoCommand)).SubCommands);
    }

    [Theory]
    [InlineData("loose", true)]
    [InlineData("exact", false)]
    [InlineData("tag", false)]
    public void TryDescribe_WhenASubCommandDeclaresIgnoreExtraArgs_KeepsItPerSubCommand(string name, bool expected)
    {
        ConsoleCommandDescriptor descriptor = CommandMetadata.Describe(typeof(ProfileCommand));

        Assert.True(descriptor.IgnoreExtraArgs);
        Assert.Equal(expected, descriptor.SubCommands.Single(subCommand => subCommand.Name == name).IgnoreExtraArgs);
    }

    [Fact]
    public void TryDescribe_WhenASubCommandIsNamedLikeItsCommand_AcceptsIt()
    {
        bool described = CommandMetadata.TryDescribe(typeof(SelfNamedCommand), out ConsoleCommandDescriptor? descriptor, out string? error);

        Assert.True(described, error);
        Assert.Equal("self", descriptor!.Name);
        Assert.Equal("self", Assert.Single(descriptor.SubCommands).Name);
    }

    [Theory]
    [InlineData(typeof(ProfileCommand))]
    [InlineData(typeof(VaultCommand))]
    [InlineData(typeof(SayCommand))]
    public void TryDescribe_WhenSubCommandsEndInATokenOrParamsOrReturnValueTask_AcceptsThem(Type commandType)
    {
        Assert.True(CommandMetadata.TryDescribe(commandType, out _, out string? error), error);
    }

    [Fact]
    public void TryDescribe_WhenAQuotesSubCommandExampleHasWhitespace_QuotesIt()
    {
        ConsoleCommandDescriptor descriptor = CommandMetadata.Describe(typeof(SayCommand));

        Assert.Equal("\"two words\"", Assert.Single(descriptor.SubCommands).Example);
    }
}
