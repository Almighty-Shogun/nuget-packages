using System.Reflection;

namespace AlmightyShogun.Utils.Tests;

public sealed class TypeDiscoveryTests
{
    // Every concrete greeter of this assembly, sorted by name: SkipAutoRegistration does not apply to discovery.
    private static readonly Type[] _concreteGreeters =
        [typeof(DutchGreeter), typeof(EnglishGreeter), typeof(SkippedGreeter), typeof(SubclassOfSkippedGreeter)];

    private static readonly Assembly _testAssembly = typeof(TypeDiscoveryTests).Assembly;

    private static readonly Comparer<Type> _byName = Comparer<Type>.Create((left, right) => string.CompareOrdinal(left.Name, right.Name));

    [Fact]
    public void FindAssignableTypes_WhenCalledWithoutAssemblies_ScansTheCallingAssembly()
    {
        IEnumerable<Type> types = TypeDiscovery.FindAssignableTypes<IGreeter>();

        Assert.Equal(_concreteGreeters, types.Order(_byName));
    }

    [Fact]
    public void FindAssignableTypes_WhenCalledWithoutAssembliesForATypeOfAnotherAssembly_ScansTheCallingAssembly()
    {
        // IServiceRegistry lives in the package, which implements it nowhere; only this assembly does.
        IEnumerable<Type> types = TypeDiscovery.FindAssignableTypes<IServiceRegistry>();

        Assert.Equal([typeof(GreeterRegistry)], types);
    }

    [Fact]
    public void FindAssignableTypes_WhenGivenAnAssembly_ScansIt()
    {
        IEnumerable<Type> types = TypeDiscovery.FindAssignableTypes<IGreeter>(_testAssembly);

        Assert.Equal(_concreteGreeters, types.Order(_byName));
    }

    [Fact]
    public void FindAssignableTypes_WhenGivenAssemblies_ScansThem()
    {
        IEnumerable<Type> types = TypeDiscovery.FindAssignableTypes<IGreeter>([typeof(TypeDiscovery).Assembly, _testAssembly]);

        Assert.Equal(_concreteGreeters, types.Order(_byName));
    }

    [Fact]
    public void FindAssignableTypes_WhenGivenNoAssemblies_ReturnsNothing()
    {
        Assert.Empty(TypeDiscovery.FindAssignableTypes<IGreeter>([]));
    }

    [Fact]
    public void FindAssignableTypes_WhenTypesAreInterfacesOrAbstract_LeavesThemOut()
    {
        var assembly = new FakeAssembly(typeof(IGreeter), typeof(IFormalGreeter), typeof(AbstractGreeter), typeof(EnglishGreeter));

        Assert.Equal([typeof(EnglishGreeter)], TypeDiscovery.FindAssignableTypes<IGreeter>(assembly));
    }

    [Fact]
    public void FindAssignableTypes_WhenATypeIsAnOpenGeneric_LeavesItOut()
    {
        var assembly = new FakeAssembly(typeof(Handler<>));

        Assert.Empty(TypeDiscovery.FindAssignableTypes<IHandler>(assembly));
    }

    [Fact]
    public void FindAssignableTypes_WhenATypeIsNestedInAGenericType_LeavesItOut()
    {
        var assembly = new FakeAssembly(typeof(HandlerHost<>.NestedHandler));

        Assert.Empty(TypeDiscovery.FindAssignableTypes<IHandler>(assembly));
    }

    [Fact]
    public void FindAssignableTypes_WhenATypeDerivesFromAClosedGeneric_IncludesOnlyThatType()
    {
        // This assembly also holds the open Handler<T> and HandlerHost<T>.NestedHandler.
        Assert.Equal([typeof(IntHandler)], TypeDiscovery.FindAssignableTypes<IHandler>());
    }

    [Fact]
    public void FindAssignableTypes_WhenCalledWithoutAssemblies_IsNeverInlined()
    {
        // Inlined into its caller, Assembly.GetCallingAssembly would return the caller's caller.
        MethodInfo? method = typeof(TypeDiscovery).GetMethod(nameof(TypeDiscovery.FindAssignableTypes), 1, Type.EmptyTypes);

        Assert.NotNull(method);
        Assert.True(
            method.MethodImplementationFlags.HasFlag(MethodImplAttributes.NoInlining),
            "FindAssignableTypes<T>() is not marked MethodImplOptions.NoInlining."
        );
    }

    [Fact]
    public void FindAssignableTypes_WhenTypesAreNotAssignable_LeavesThemOut()
    {
        var assembly = new FakeAssembly(typeof(Clock), typeof(Order), typeof(DutchGreeter));

        Assert.Equal([typeof(DutchGreeter)], TypeDiscovery.FindAssignableTypes<IGreeter>(assembly));
    }

    [Fact]
    public void FindAssignableTypes_WhenTheTypeIsConcrete_IncludesTheTypeItself()
    {
        Assert.Equal([typeof(Clock), typeof(UtcClock)], TypeDiscovery.FindAssignableTypes<Clock>().Order(_byName));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FindAssignableTypes_WhenGivenSeveralAssemblies_ReturnsTheirTypesInTheOrderGiven(bool reversed)
    {
        var english = new FakeAssembly(typeof(EnglishGreeter));
        var dutch = new FakeAssembly(typeof(DutchGreeter));

        Assembly[] assemblies = reversed ? [dutch, english] : [english, dutch];
        Type[] expected = reversed ? [typeof(DutchGreeter), typeof(EnglishGreeter)] : [typeof(EnglishGreeter), typeof(DutchGreeter)];

        Assert.Equal(expected, TypeDiscovery.FindAssignableTypes<IGreeter>(assemblies));
    }

    [Fact]
    public void FindAssignableTypes_WhenNotEnumerated_DoesNotReadTheAssembly()
    {
        var assembly = new FakeAssembly(typeof(EnglishGreeter));

        IEnumerable<Type> types = TypeDiscovery.FindAssignableTypes<IGreeter>(assembly);

        Assert.True(assembly.GetTypesCalls is 0, "The assembly was read before the types were enumerated.");

        _ = types.ToArray();

        Assert.Equal(1, assembly.GetTypesCalls);
    }

    [Fact]
    public void FindAssignableTypes_WhenTypesOfTheAssemblyCannotBeLoaded_ThrowsWhenEnumerated()
    {
        var assembly = new FakeAssembly(
            () => throw new ReflectionTypeLoadException([typeof(EnglishGreeter), null], [new TypeLoadException()])
        );

        IEnumerable<Type> types = TypeDiscovery.FindAssignableTypes<IGreeter>(assembly);

        Assert.Throws<ReflectionTypeLoadException>(() => types.ToArray());
    }
}
