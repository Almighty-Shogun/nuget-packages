using System.Reflection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.Utils.Tests;

public sealed class ServiceCollectionExtensionsTests
{
    private static readonly Assembly _testAssembly = typeof(ServiceCollectionExtensionsTests).Assembly;

    private static readonly Comparer<Type> _byName = Comparer<Type>.Create((left, right) => string.CompareOrdinal(left.Name, right.Name));

    // Every concrete greeter of this assembly except SkippedGreeter, sorted by name.
    private static readonly Type[] _registeredGreeters = [typeof(DutchGreeter), typeof(EnglishGreeter), typeof(SubclassOfSkippedGreeter)];

    [Fact]
    public void AddService_WhenCalled_AppliesTheRegistrationsOfTheRegistryToTheCollection()
    {
        var services = new ServiceCollection();

        IServiceCollection returned = services.AddService<GreeterRegistry>();

        ServiceDescriptor descriptor = Assert.Single(services);

        Assert.Same(services, returned);
        Assert.Equal((typeof(IGreeter), typeof(EnglishGreeter)), (descriptor.ServiceType, descriptor.ImplementationType));
    }

    [Fact]
    public void AddConfiguration_WhenTheSectionIsValid_BindsItToTheOptions()
    {
        var services = new ServiceCollection();

        IServiceCollection returned = services.AddConfiguration<ImportOptions>(Section(("Name", "Orders"), ("BatchSize", "50")));

        using ServiceProvider provider = services.BuildServiceProvider();
        ImportOptions options = provider.GetRequiredService<IOptions<ImportOptions>>().Value;

        Assert.Same(services, returned);
        Assert.Equal(("Orders", 50), (options.Name, options.BatchSize));
    }

    [Fact]
    public void AddConfiguration_WhenAValueIsInvalid_FailsWithAMessageNamingTheProperty()
    {
        using ServiceProvider provider = new ServiceCollection()
            .AddConfiguration<ImportOptions>(Section(("Name", "Orders"), ("BatchSize", "500")))
            .BuildServiceProvider();

        var exception = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<ImportOptions>>().Value);

        Assert.Contains(nameof(ImportOptions.BatchSize), exception.Message);
    }

    [Fact]
    public void AddConfiguration_WhenDataAnnotationsAreNotValidated_ReturnsInvalidOptions()
    {
        using ServiceProvider provider = new ServiceCollection()
            .AddConfiguration<ImportOptions>(Section(("BatchSize", "500")), false)
            .BuildServiceProvider();

        ImportOptions options = provider.GetRequiredService<IOptions<ImportOptions>>().Value;

        Assert.Equal((null, 500), (options.Name, options.BatchSize));
    }

    [Fact]
    public async Task AddConfiguration_WhenValidatedOnStart_FailsAtStartup()
    {
        await using ServiceProvider provider = new ServiceCollection()
            .AddConfiguration<ImportOptions>(Section(("BatchSize", "500")))
            .BuildServiceProvider();

        var validator = provider.GetRequiredService<IAsyncStartupValidator>();

        var exception = await Assert.ThrowsAsync<OptionsValidationException>(
            async () => await validator.ValidateAsync(TestContext.Current.CancellationToken)
        );

        Assert.Equal(typeof(ImportOptions), exception.OptionsType);
    }

    [Fact]
    public async Task AddConfiguration_WhenNotValidatedOnStart_DoesNotFailAtStartup()
    {
        await using ServiceProvider provider = new ServiceCollection()
            .AddConfiguration<ImportOptions>(Section(("BatchSize", "500")), validateOnStart: false)
            .BuildServiceProvider();

        IAsyncStartupValidator? validator = provider.GetService<IAsyncStartupValidator>();

        if (validator is not null)
        {
            await validator.ValidateAsync(TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public void ReplaceService_WhenTheServiceIsRegistered_ReplacesTheRegistration()
    {
        var services = new ServiceCollection();

        services.AddScoped<IGreeter, EnglishGreeter>();
        IServiceCollection returned = services.ReplaceService<IGreeter, DutchGreeter>();

        ServiceDescriptor descriptor = Assert.Single(services);

        Assert.Same(services, returned);
        Assert.Equal((typeof(DutchGreeter), ServiceLifetime.Singleton), (descriptor.ImplementationType, descriptor.Lifetime));
    }

    [Fact]
    public void ReplaceService_WhenTheServiceIsRegisteredTwice_ReplacesOnlyTheFirstRegistration()
    {
        var services = new ServiceCollection();

        services.AddSingleton<IGreeter, EnglishGreeter>();
        services.AddSingleton<IGreeter, SkippedGreeter>();
        services.ReplaceService<IGreeter, DutchGreeter>();

        Assert.Equal([typeof(SkippedGreeter), typeof(DutchGreeter)], services.Select(descriptor => descriptor.ImplementationType));
    }

    [Fact]
    public void ReplaceService_WhenTheServiceIsNotRegistered_AddsTheRegistration()
    {
        var services = new ServiceCollection();

        services.ReplaceService<IGreeter, DutchGreeter>();

        ServiceDescriptor descriptor = Assert.Single(services);

        Assert.Equal((typeof(IGreeter), typeof(DutchGreeter)), (descriptor.ServiceType, descriptor.ImplementationType));
    }

    [Theory]
    [InlineData(ServiceLifetime.Scoped)]
    [InlineData(ServiceLifetime.Transient)]
    [InlineData(ServiceLifetime.Singleton)]
    public void ReplaceService_WhenGivenALifetime_UsesItForTheReplacement(ServiceLifetime lifetime)
    {
        var services = new ServiceCollection();

        services.AddSingleton<IGreeter, EnglishGreeter>();
        services.ReplaceService<IGreeter, DutchGreeter>(lifetime);

        Assert.Equal(lifetime, Assert.Single(services).Lifetime);
    }

    [Fact]
    public void RegisterOnInherit_WhenCalledWithoutAssemblies_ScansTheCallingAssembly()
    {
        var services = new ServiceCollection();

        IServiceCollection returned = services.RegisterOnInherit<IGreeter>();

        Assert.Same(services, returned);
        Assert.Equal(_registeredGreeters, Implementations(services, typeof(IGreeter)).Order(_byName));
    }

    [Fact]
    public void RegisterOnInherit_WhenCalledWithoutAssembliesForABaseTypeOfAnotherAssembly_ScansTheCallingAssembly()
    {
        var services = new ServiceCollection();

        // IServiceRegistry lives in the package, which implements it nowhere; only this assembly does.
        services.RegisterOnInherit<IServiceRegistry>();

        Assert.Equal([typeof(GreeterRegistry)], Implementations(services, typeof(IServiceRegistry)));
    }

    [Fact]
    public void RegisterOnInherit_WhenCalledWithoutAssemblies_IsNeverInlined()
    {
        // The extension block compiles to a static method that takes the service collection first. Inlined into its
        // caller, Assembly.GetCallingAssembly would return the caller's caller.
        Type[] parameters = [typeof(IServiceCollection), typeof(ServiceLifetime), typeof(bool), typeof(Func<Type, bool>)];
        MethodInfo? method = typeof(ServiceCollectionExtensions).GetMethod("RegisterOnInherit", 1, parameters);

        Assert.NotNull(method);
        Assert.True(
            method.MethodImplementationFlags.HasFlag(MethodImplAttributes.NoInlining),
            "RegisterOnInherit<T>(ServiceLifetime, bool, Func<Type, bool>?) is not marked MethodImplOptions.NoInlining."
        );
    }

    [Fact]
    public void RegisterOnInherit_WhenGivenAssemblies_ScansThem()
    {
        var services = new ServiceCollection();

        IServiceCollection returned = services.RegisterOnInherit<IGreeter>([_testAssembly]);

        Assert.Same(services, returned);
        Assert.Equal(_registeredGreeters, Implementations(services, typeof(IGreeter)).Order(_byName));
    }

    [Fact]
    public void RegisterOnInherit_WhenGivenNoAssemblies_RegistersNothing()
    {
        var services = new ServiceCollection();

        services.RegisterOnInherit<IGreeter>([]);

        Assert.Empty(services);
    }

    [Fact]
    public void RegisterOnInherit_WhenTheAssemblyHasNoImplementations_RegistersNothing()
    {
        var services = new ServiceCollection();

        services.RegisterOnInherit<IGreeter>([typeof(TypeDiscovery).Assembly]);

        Assert.Empty(services);
    }

    [Fact]
    public void RegisterOnInherit_WhenRegisteredAsBaseType_ResolvesEveryImplementationAsTheBaseType()
    {
        using ServiceProvider provider = new ServiceCollection()
            .RegisterOnInherit<IGreeter>()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });

        Assert.Equal(_registeredGreeters, provider.GetServices<IGreeter>().Select(greeter => greeter.GetType()).Order(_byName));
    }

    [Fact]
    public void RegisterOnInherit_WhenOpenGenericImplementationsExist_BuildsAndResolvesOnlyTheClosedOnes()
    {
        // This assembly holds the open Handler<T> and HandlerHost<T>.NestedHandler beside the closed IntHandler.
        using ServiceProvider provider = new ServiceCollection()
            .RegisterOnInherit<IHandler>()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });

        Assert.Equal([typeof(IntHandler)], provider.GetServices<IHandler>().Select(handler => handler.GetType()));
    }

    [Fact]
    public void RegisterOnInherit_WhenNotRegisteredAsBaseType_RegistersEachImplementationAsItself()
    {
        var services = new ServiceCollection();

        services.RegisterOnInherit<IGreeter>(ServiceLifetime.Singleton, false);

        Assert.Empty(Implementations(services, typeof(IGreeter)));
        Assert.All(services, descriptor => Assert.Equal(descriptor.ServiceType, descriptor.ImplementationType));
        Assert.Equal(_registeredGreeters, services.Select(descriptor => descriptor.ServiceType).Order(_byName));
    }

    [Fact]
    public void RegisterOnInherit_WhenNotRegisteredAsBaseTypeAndOpenGenericsExist_RegistersOnlyTheClosedOnes()
    {
        var services = new ServiceCollection();

        // This assembly holds the open Handler<T> and HandlerHost<T>.NestedHandler beside the closed IntHandler.
        services.RegisterOnInherit<IHandler>(ServiceLifetime.Singleton, false);

        Assert.Equal([typeof(IntHandler)], services.Select(descriptor => descriptor.ServiceType));
    }

    [Fact]
    public void RegisterOnInherit_WhenNoLifetimeIsGiven_RegistersSingletons()
    {
        var services = new ServiceCollection();

        services.RegisterOnInherit<IGreeter>();

        Assert.All(services, descriptor => Assert.Equal(ServiceLifetime.Singleton, descriptor.Lifetime));
    }

    [Theory]
    [InlineData(ServiceLifetime.Scoped, true)]
    [InlineData(ServiceLifetime.Scoped, false)]
    [InlineData(ServiceLifetime.Transient, true)]
    [InlineData(ServiceLifetime.Transient, false)]
    [InlineData(ServiceLifetime.Singleton, true)]
    [InlineData(ServiceLifetime.Singleton, false)]
    public void RegisterOnInherit_WhenGivenALifetime_UsesItForEveryRegistration(ServiceLifetime lifetime, bool registerAsBaseType)
    {
        var services = new ServiceCollection();

        services.RegisterOnInherit<IGreeter>(lifetime, registerAsBaseType);

        Assert.Equal(_registeredGreeters.Length, services.Count);
        Assert.All(services, descriptor => Assert.Equal(lifetime, descriptor.Lifetime));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RegisterOnInherit_WhenScanningTwice_RegistersEachTypeOnce(bool registerAsBaseType)
    {
        var services = new ServiceCollection();

        services.RegisterOnInherit<IGreeter>([_testAssembly, _testAssembly], ServiceLifetime.Singleton, registerAsBaseType);
        services.RegisterOnInherit<IGreeter>([_testAssembly], ServiceLifetime.Singleton, registerAsBaseType);

        Assert.Equal(_registeredGreeters, services.Select(descriptor => descriptor.ImplementationType!).Order(_byName));
    }

    [Fact]
    public void RegisterOnInherit_WhenGivenAFilter_RegistersOnlyTheTypesItAccepts()
    {
        var services = new ServiceCollection();

        services.RegisterOnInherit<IGreeter>(filter: type => type == typeof(DutchGreeter));

        Assert.Equal([typeof(DutchGreeter)], Implementations(services, typeof(IGreeter)));
    }

    [Fact]
    public void RegisterOnInherit_WhenTheFilterAcceptsASkippedType_DoesNotRegisterIt()
    {
        var services = new ServiceCollection();

        services.RegisterOnInherit<IGreeter>(filter: type => type == typeof(SkippedGreeter));

        Assert.Empty(services);
    }

    [Fact]
    public void RegisterOnInherit_WhenATypeIsSkipped_RegistersItsSubclassWithoutTheAttribute()
    {
        var services = new ServiceCollection();

        services.RegisterOnInherit<IGreeter>();

        Type[] implementations = Implementations(services, typeof(IGreeter));

        Assert.DoesNotContain(typeof(SkippedGreeter), implementations);
        Assert.Contains(typeof(SubclassOfSkippedGreeter), implementations);
    }

    [Fact]
    public void RegisterOnInherit_WhenAnImplementationIsRegisteredAsTheBaseType_DoesNotRegisterItAgain()
    {
        var services = new ServiceCollection();

        services.AddScoped<IGreeter, EnglishGreeter>();
        services.RegisterOnInherit<IGreeter>();

        ServiceDescriptor english = Assert.Single(services, descriptor => descriptor.ImplementationType == typeof(EnglishGreeter));

        Assert.Equal(ServiceLifetime.Scoped, english.Lifetime);
        Assert.Equal(_registeredGreeters.Length, services.Count);
    }

    [Fact]
    public void RegisterOnInherit_WhenNotRegisteredAsBaseTypeAndATypeIsRegistered_KeepsTheEarlierRegistration()
    {
        var services = new ServiceCollection();
        var english = new EnglishGreeter();

        services.AddSingleton(english);
        services.RegisterOnInherit<IGreeter>(ServiceLifetime.Transient, false);

        ServiceDescriptor descriptor = Assert.Single(services, registration => registration.ServiceType == typeof(EnglishGreeter));

        Assert.Same(english, descriptor.ImplementationInstance);
    }

    [Fact]
    public void RegisterOnInherit_WhenTheBaseTypeIsConcrete_RegistersItAndItsSubclassesAsTheBaseType()
    {
        var services = new ServiceCollection();

        services.RegisterOnInherit<Clock>();

        Assert.Equal([typeof(Clock), typeof(UtcClock)], Implementations(services, typeof(Clock)).Order(_byName));
    }

    [Fact]
    public void RegisterOnInherit_WhenTheConcreteBaseTypeIsScannedTwice_RegistersItOnce()
    {
        var services = new ServiceCollection();

        services.RegisterOnInherit<Clock>();
        services.RegisterOnInherit<Clock>();

        Assert.Equal([typeof(Clock), typeof(UtcClock)], Implementations(services, typeof(Clock)).Order(_byName));
    }

    [Fact]
    public void RegisterOnInherit_WhenTheConcreteBaseTypeIsRegisteredByType_DoesNotRegisterItAgain()
    {
        var services = new ServiceCollection();

        services.AddScoped<Clock>();
        services.RegisterOnInherit<Clock>();

        Assert.Equal([typeof(Clock), typeof(UtcClock)], Implementations(services, typeof(Clock)).Order(_byName));
        Assert.Equal(ServiceLifetime.Scoped, services[0].Lifetime);
    }

    [Fact]
    public void RegisterOnInherit_WhenTheConcreteBaseTypeIsRegisteredByInstance_DoesNotRegisterItAgain()
    {
        var services = new ServiceCollection();
        var clock = new Clock();

        services.AddSingleton(clock);
        services.RegisterOnInherit<Clock>();

        Assert.Equal(2, services.Count);
        Assert.Same(clock, services[0].ImplementationInstance);
        Assert.Equal(typeof(UtcClock), services[1].ImplementationType);
    }

    [Fact]
    public void RegisterOnInherit_WhenTheConcreteBaseTypeIsRegisteredByFactory_DoesNotRegisterItAgain()
    {
        var services = new ServiceCollection();

        services.AddSingleton<Clock>(_ => new Clock());
        services.RegisterOnInherit<Clock>();

        Assert.Equal(2, services.Count);
        Assert.NotNull(services[0].ImplementationFactory);
        Assert.Equal(typeof(UtcClock), services[1].ImplementationType);
    }

    [Fact]
    public void RegisterOnInherit_WhenTheConcreteBaseTypeIsRegisteredByAFactoryReturningObject_RegistersItAgain()
    {
        var services = new ServiceCollection();

        // The factory's declared return type is object, so the registration is not recognized as one of Clock.
        services.AddSingleton(typeof(Clock), _ => new Clock());
        services.RegisterOnInherit<Clock>();

        Assert.Equal(3, services.Count);
        Assert.NotNull(services[0].ImplementationFactory);
        Assert.Equal([typeof(Clock), typeof(UtcClock)], Implementations(services, typeof(Clock)).Order(_byName));
    }

    [Fact]
    public void RegisterOnInherit_WhenTheConcreteBaseTypeImplementsAnotherServiceType_RegistersItAsItself()
    {
        var services = new ServiceCollection();

        services.AddSingleton<object, Clock>();
        services.RegisterOnInherit<Clock>();

        Assert.Equal([typeof(Clock)], Implementations(services, typeof(object)));
        Assert.Equal([typeof(Clock), typeof(UtcClock)], Implementations(services, typeof(Clock)).Order(_byName));
    }

    [Fact]
    public void RegisterOnInherit_WhenTheConcreteBaseTypeIsRegisteredWithAnotherImplementation_RegistersItToo()
    {
        var services = new ServiceCollection();

        services.AddSingleton<Clock, UtcClock>();
        services.RegisterOnInherit<Clock>();

        Assert.Equal([typeof(UtcClock), typeof(Clock)], Implementations(services, typeof(Clock)));
    }

    [Fact]
    public void RegisterOnInherit_WhenTheConcreteBaseTypeIsOnlyKeyed_RegistersItAndKeepsTheKeyedRegistration()
    {
        var services = new ServiceCollection();

        services.AddKeyedSingleton<Clock>("local");
        services.RegisterOnInherit<Clock>();

        using ServiceProvider provider = services.BuildServiceProvider();

        Assert.Equal(3, services.Count);
        Assert.Single(services, descriptor => descriptor is { IsKeyedService: false } && descriptor.ImplementationType == typeof(Clock));
        Assert.NotNull(provider.GetKeyedService<Clock>("local"));
    }

    // The implementation types registered as the service type, in the order of registration.
    private static Type[] Implementations(IServiceCollection services, Type serviceType) => services
        .Where(descriptor => descriptor.ServiceType == serviceType)
        .Select(descriptor => descriptor.ImplementationType ?? descriptor.ImplementationInstance?.GetType())
        .OfType<Type>()
        .ToArray();

    private static IConfigurationSection Section(params (string Key, string Value)[] values) => new ConfigurationBuilder()
        .AddInMemoryCollection(values.Select(value => new KeyValuePair<string, string?>($"Import:{value.Key}", value.Value)))
        .Build()
        .GetSection("Import");
}
