using System.Reflection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.ConsoleCommands.Tests;

public sealed class ConsoleCommandExtensionsTests
{
    [Fact]
    public void AddConsoleCommands_WhenCalledTwice_RegistersTheHandlerAndDispatcherOnce()
    {
        ServiceCollection services = new();

        services.AddConsoleCommands().AddConsoleCommands();

        ServiceDescriptor handler = Assert.Single(services, descriptor => descriptor.ServiceType == typeof(IConsoleCommandHandler));
        ServiceDescriptor dispatcher = Assert.Single(services, descriptor => descriptor.ServiceType == typeof(ConsoleCommandDispatcher));

        Assert.Equal(ServiceLifetime.Singleton, handler.Lifetime);
        Assert.Equal(typeof(ConsoleCommandHandler), handler.ImplementationType);
        Assert.Equal(ServiceLifetime.Singleton, dispatcher.Lifetime);
    }

    [Fact]
    public void RegisterConsoleCommands_WhenCalledWithoutAssemblies_ScansTheCallingAssembly()
    {
        ServiceCollection services = new();

        services.RegisterConsoleCommands();

        string[] names = [.. Descriptors(services).Select(descriptor => descriptor.Name)];

        Assert.Contains("discoverable", names);
        Assert.DoesNotContain("skipped", names);
        Assert.DoesNotContain("abstract", names);
        Assert.DoesNotContain("generic", names);
    }

    [Fact]
    public void RegisterConsoleCommands_WhenGivenAnAssembly_RegistersEachCommandAsTransientWithItsDescriptor()
    {
        Assembly assembly = DynamicCommandAssembly.Create(
            new DynamicCommand("FirstCommand", "first") { Aliases = ["f"] },
            new DynamicCommand("SecondCommand", "second")
        );
        ServiceCollection services = new();

        services.RegisterConsoleCommands([assembly]);

        Assert.Equal(["first", "second"], Descriptors(services).Select(descriptor => descriptor.Name).Order());

        foreach (Type commandType in assembly.GetTypes())
        {
            ServiceDescriptor registration = Assert.Single(services, descriptor => descriptor.ServiceType == commandType);

            Assert.Equal(ServiceLifetime.Transient, registration.Lifetime);
            Assert.Equal(commandType, registration.ImplementationType);
        }
    }

    [Fact]
    public void RegisterConsoleCommands_WhenCalledTwiceWithTheSameAssembly_RegistersEachCommandOnce()
    {
        Assembly assembly = DynamicCommandAssembly.Create(new DynamicCommand("FirstCommand", "first") { Aliases = ["f"] });
        ServiceCollection services = new();

        services.RegisterConsoleCommands([assembly]).RegisterConsoleCommands([assembly]);

        Assert.Single(Descriptors(services));
        Assert.Single(services, descriptor => descriptor.ServiceType == assembly.GetTypes().Single());
    }

    [Fact]
    public void RegisterConsoleCommands_WhenTheCommandTypeIsAlreadyRegistered_KeepsThatRegistration()
    {
        Type commandType = DynamicCommandAssembly.CreateType(new DynamicCommand("FirstCommand", "first"));
        ServiceCollection services = new();

        services.AddSingleton(commandType);
        services.RegisterConsoleCommands([commandType.Assembly]);

        ServiceDescriptor registration = Assert.Single(services, descriptor => descriptor.ServiceType == commandType);

        Assert.Equal(ServiceLifetime.Singleton, registration.Lifetime);
        Assert.Single(Descriptors(services));
    }

    [Fact]
    public void RegisterConsoleCommands_WhenACommandIsSkippedAbstractOrAnOpenGeneric_DoesNotRegisterIt()
    {
        ServiceCollection services = new();

        services.RegisterConsoleCommands([
            DynamicCommandAssembly.Create(
                new DynamicCommand("SkippedCommand", "skipped") { SkipRegistration = true },
                new DynamicCommand("AbstractCommand", "abstract") { IsAbstract = true, Parameters = [new DynamicParameter("stream", typeof(Stream))] },
                new DynamicCommand("GenericCommand", "generic") { IsGeneric = true, Parameters = [new DynamicParameter("stream", typeof(Stream))] },
                new DynamicCommand("ConcreteCommand", "concrete")
            )
        ]);

        Assert.Equal(["concrete"], Descriptors(services).Select(descriptor => descriptor.Name));
    }

    [Theory]
    [InlineData("shared", new string[0], "SHARED", "Command name or alias 'SHARED' is claimed by both FirstCommand and SecondCommand.")]
    [InlineData("first", new[] { "x" }, "X", "Command name or alias 'X' is claimed by both FirstCommand and SecondCommand.")]
    public void RegisterConsoleCommands_WhenTwoCommandsClaimOneName_ThrowsInvalidOperationException(
        string firstName,
        string[] firstAliases,
        string secondAlias,
        string expected
    )
    {
        Assembly assembly = DynamicCommandAssembly.Create(
            new DynamicCommand("FirstCommand", firstName) { Aliases = firstAliases },
            new DynamicCommand("SecondCommand", "second") { Aliases = [secondAlias] }
        );

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => new ServiceCollection().RegisterConsoleCommands([assembly]));

        Assert.Equal(expected, exception.Message);
    }

    [Fact]
    public void RegisterConsoleCommands_WhenTwoCommandsShareTheirPrimaryName_ThrowsInvalidOperationException()
    {
        Assembly assembly = DynamicCommandAssembly.Create(
            new DynamicCommand("FirstCommand", "status"),
            new DynamicCommand("SecondCommand", "Status")
        );

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => new ServiceCollection().RegisterConsoleCommands([assembly]));

        Assert.Equal("Command name or alias 'Status' is claimed by both FirstCommand and SecondCommand.", exception.Message);
    }

    [Fact]
    public void RegisterConsoleCommands_WhenANewCommandClaimsANameRegisteredEarlier_ThrowsInvalidOperationException()
    {
        ServiceCollection services = new();

        services.RegisterConsoleCommands([DynamicCommandAssembly.Create(new DynamicCommand("FirstCommand", "status"))]);

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => services.RegisterConsoleCommands([DynamicCommandAssembly.Create(new DynamicCommand("SecondCommand", "other") { Aliases = ["status"] })])
        );

        Assert.Equal("Command name or alias 'status' is claimed by both FirstCommand and SecondCommand.", exception.Message);
        Assert.Single(Descriptors(services));
    }

    [Fact]
    public void RegisterConsoleCommands_WhenOneCommandIsInvalid_RegistersNoneOfTheAssembly()
    {
        ServiceCollection services = new();

        Assert.Throws<InvalidOperationException>(() => services.RegisterConsoleCommands([
            DynamicCommandAssembly.Create(
                new DynamicCommand("ValidCommand", "valid"),
                new DynamicCommand("InvalidCommand", "invalid") { Parameters = [new DynamicParameter("stream", typeof(Stream))] }
            )
        ]));

        Assert.Empty(services);
    }

    [Theory]
    [InlineData(typeof(Stream), false, "Stream")]
    [InlineData(typeof(Span<int>), false, "Span`1")]
    [InlineData(typeof(IEnumerable<string>), true, "IEnumerable`1")]
    public void RegisterConsoleCommands_WhenAParameterTypeCannotBeBound_ThrowsInvalidOperationException(
        Type parameterType,
        bool isParams,
        string typeName
    )
    {
        DynamicCommand command = new("UnbindableCommand", "unbindable") { Parameters = [new DynamicParameter("input", parameterType, isParams)] };

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => new ServiceCollection().RegisterConsoleCommands([DynamicCommandAssembly.Create(command)])
        );

        Assert.Equal(
            $"UnbindableCommand.ExecuteAsync cannot declare the parameter 'input' of type {typeName}, because a console argument cannot be "
            + "converted to it.",
            exception.Message
        );
    }

    [Fact]
    public void RegisterConsoleCommands_WhenTheArgumentParsingModeIsUndefined_ThrowsInvalidOperationException()
    {
        DynamicCommand command = new("UndefinedModeCommand", "undefined") { ArgumentParsing = (ArgumentParsingMode)42 };

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => new ServiceCollection().RegisterConsoleCommands([DynamicCommandAssembly.Create(command)])
        );

        Assert.Equal("UndefinedModeCommand declares the unknown argument parsing mode '42'.", exception.Message);
    }

    [Theory]
    [InlineData(ArgumentParsingMode.Spaces, "production true")]
    [InlineData(ArgumentParsingMode.Spaces, "")]
    [InlineData(ArgumentParsingMode.Quotes, "say \"hi\"")]
    public void RegisterConsoleCommands_WhenTheExampleCannotBeRepresented_ThrowsInvalidOperationException(
        ArgumentParsingMode argumentParsing,
        string argument
    )
    {
        DynamicCommand command = new("DeployCommand", "deploy") { Example = [argument], ArgumentParsing = argumentParsing };

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => new ServiceCollection().RegisterConsoleCommands([DynamicCommandAssembly.Create(command)])
        );

        Assert.StartsWith("DeployCommand declares", exception.Message);
    }

    [Fact]
    public void RegisterConsoleCommands_WhenTheExampleIsNull_ThrowsArgumentNullExceptionForArgs()
    {
        DynamicCommand command = new("NullExampleCommand", "nullexample") { DeclaresNullExample = true };

        ArgumentNullException exception = Assert.Throws<ArgumentNullException>(
            () => new ServiceCollection().RegisterConsoleCommands([DynamicCommandAssembly.Create(command)])
        );

        Assert.Equal("args", exception.ParamName);
    }

    [Theory]
    [InlineData("two words")]
    [InlineData(" ")]
    public void RegisterConsoleCommands_WhenTheCommandNameIsInvalid_ThrowsArgumentException(string name)
    {
        Assembly assembly = DynamicCommandAssembly.Create(new DynamicCommand("InvalidNameCommand", name));

        ArgumentException exception = Assert.Throws<ArgumentException>(() => new ServiceCollection().RegisterConsoleCommands([assembly]));

        Assert.Equal("name", exception.ParamName);
    }

    [Fact]
    public async Task RegisterConsoleCommands_WhenCombinedWithAddConsoleCommands_DispatchesTheRegisteredCommands()
    {
        RecordingLogger<ConsoleCommandHandler> logger = new();
        ServiceCollection services = new();

        services.AddSingleton<ILogger<ConsoleCommandHandler>>(logger);
        services.RegisterConsoleCommands().AddConsoleCommands();

        await using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        Assert.IsType<ConsoleCommandHandler>(provider.GetRequiredService<IConsoleCommandHandler>());

        ConsoleCommandErrorEvent? failure = await provider.GetRequiredService<ConsoleCommandDispatcher>()
            .DispatchAsync("DISC 3", TestContext.Current.CancellationToken);

        Assert.Null(failure);
        Assert.Empty(logger.Entries);
    }

    [Fact]
    public async Task RegisterConsoleCommands_WhenACommandHasOnlySubCommands_RegistersAndDispatchesIt()
    {
        RecordingLogger<ConsoleCommandHandler> logger = new();
        ServiceCollection services = new();

        services.AddSingleton<ILogger<ConsoleCommandHandler>>(logger);
        services.RegisterConsoleCommands([
            DynamicCommandAssembly.Create(new DynamicCommand("GateCommand", "gate")
            {
                HasHandler = false,
                SubCommands = [new DynamicSubCommand("OpenAsync", "open") { Parameters = [new DynamicParameter("count", typeof(int))] }]
            })
        ]).AddConsoleCommands();

        ConsoleCommandDescriptor descriptor = Assert.Single(Descriptors(services));

        Assert.Null(descriptor.HandlerMethod);
        Assert.Equal("open", Assert.Single(descriptor.SubCommands).Name);

        await using ServiceProvider provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        ConsoleCommandErrorEvent? failure = await provider.GetRequiredService<ConsoleCommandDispatcher>()
            .DispatchAsync("GATE open 3", TestContext.Current.CancellationToken);

        Assert.Null(failure);
        Assert.Empty(logger.Entries);
    }

    [Fact]
    public void RegisterConsoleCommands_WhenASubCommandIsNamedLikeAnotherCommand_RegistersBoth()
    {
        ServiceCollection services = new();

        services.RegisterConsoleCommands([
            DynamicCommandAssembly.Create(
                new DynamicCommand("GateCommand", "gate") { SubCommands = [new DynamicSubCommand("OpenAsync", "open")] },
                new DynamicCommand("OpenCommand", "open")
            )
        ]);

        Assert.Equal(["gate", "open"], Descriptors(services).Select(descriptor => descriptor.Name).Order());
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
    public void RegisterConsoleCommands_WhenASubCommandShapeIsInvalid_ThrowsInvalidOperationException(string typeName, string expected)
    {
        Assembly assembly = DynamicCommandAssembly.Create(InvalidSubCommandShapes.Create(typeName));
        ServiceCollection services = new();

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => services.RegisterConsoleCommands([assembly]));

        Assert.Equal(expected, exception.Message);
        Assert.Empty(services);
    }

    private static ConsoleCommandDescriptor[] Descriptors(IServiceCollection services) =>
    [
        .. services
            .Where(descriptor => descriptor.ServiceType == typeof(ConsoleCommandDescriptor))
            .Select(descriptor => (ConsoleCommandDescriptor)descriptor.ImplementationInstance!)
    ];
}
