using System.Reflection;

namespace AlmightyShogun.ConsoleCommands.Tests;

public sealed class CommandMetadataTests
{
    [Theory]
    [InlineData(typeof(UnattributedCommand), "UnattributedCommand must define ConsoleCommandAttribute on the class.")]
    [InlineData(typeof(UndefinedParsingCommand), "UndefinedParsingCommand declares the unknown argument parsing mode '99'.")]
    [InlineData(typeof(RepeatedAliasCommand), "RepeatedAliasCommand declares the command name or alias 'REPEAT' more than once.")]
    [InlineData(typeof(MissingHandlerCommand), "MissingHandlerCommand must define exactly one public instance method named ExecuteAsync.")]
    [InlineData(typeof(OverloadedHandlerCommand), "OverloadedHandlerCommand must define exactly one public instance method named ExecuteAsync.")]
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
}
