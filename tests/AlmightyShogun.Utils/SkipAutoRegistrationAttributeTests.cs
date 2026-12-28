using System.Reflection;

namespace AlmightyShogun.Utils.Tests;

public sealed class SkipAutoRegistrationAttributeTests
{
    [Fact]
    public void AttributeUsage_WhenRead_AllowsOnlyClassesAndIsNotInherited()
    {
        var usage = typeof(SkipAutoRegistrationAttribute).GetCustomAttribute<AttributeUsageAttribute>();

        Assert.NotNull(usage);
        Assert.Equal((AttributeTargets.Class, false), (usage.ValidOn, usage.Inherited));
    }

    [Fact]
    public void IsDefined_WhenTheBaseClassCarriesTheAttribute_IsFalseForTheSubclass()
    {
        Assert.True(typeof(SkippedGreeter).IsDefined(typeof(SkipAutoRegistrationAttribute)), "The skipped greeter lost its attribute.");
        Assert.False(typeof(SubclassOfSkippedGreeter).IsDefined(typeof(SkipAutoRegistrationAttribute)), "The attribute was inherited.");
    }
}
