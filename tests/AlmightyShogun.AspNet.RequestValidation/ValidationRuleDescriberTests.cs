using System.Text.RegularExpressions;
using AlmightyShogun.AspNet.Localization;
using Microsoft.Extensions.DependencyInjection;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ValidationRuleDescriberTests
{
    [Fact]
    public void Describe_WhenPropertiesCarryRules_KeysThemByTheFieldNameAClientSees()
    {
        IReadOnlyDictionary<string, IReadOnlyList<ValidationRuleDescription>> rules =
            new ValidationRuleDescriber().Describe<DescriberSignupRequest>();

        Assert.Equal(["color", "display_name", "pattern", "username"], rules.Keys.Order());
        Assert.True(rules.ContainsKey("DISPLAY_NAME"));
    }

    [Fact]
    public void Describe_WhenAPropertyCarriesNoRules_OmitsIt()
    {
        Assert.False(new ValidationRuleDescriber().Describe<DescriberSignupRequest>().ContainsKey("note"));
    }

    [Fact]
    public void Describe_WhenAnAttributeHasDefaults_ReportsEveryArgumentInConstructorOrder()
    {
        ValidationRuleDescription rule = Assert.Single(new ValidationRuleDescriber().Describe<DescriberSignupRequest>()["username"]);

        Assert.Equal("Regex", rule.Rule);
        Assert.Equal(["^[a-z0-9]+$", RegexOptions.None, "lowercase letters and digits only", 1d], rule.Arguments);
        Assert.IsType<RegexOptions>(rule.Arguments[1]);
    }

    [Fact]
    public void Describe_WhenAnEnumArgumentIsSet_ReportsItAsTheEnum()
    {
        ValidationRuleDescription rule = Assert.Single(new ValidationRuleDescriber().Describe<DescriberSignupRequest>()["pattern"]);

        Assert.Equal(RegexOptions.IgnoreCase, rule.Arguments[1]);
        Assert.Null(rule.Arguments[2]);
    }

    [Fact]
    public void Describe_WhenAnAttributeTakesAParamsArray_ReportsItAsOneArray()
    {
        ValidationRuleDescription rule = Assert.Single(new ValidationRuleDescriber().Describe<DescriberSignupRequest>()["color"]);

        Assert.Equal("In", rule.Rule);
        Assert.Equal(new object?[] { "red", "green" }, Assert.IsType<object?[]>(Assert.Single(rule.Arguments)));
    }

    [Fact]
    public void Describe_WhenAPropertyCarriesSeveralRules_ReportsEachWithoutTheAttributeSuffix()
    {
        IReadOnlyList<ValidationRuleDescription> rules = new ValidationRuleDescriber().Describe<DescriberSignupRequest>()["display_name"];

        Assert.Equal(["Min", "Required"], rules.Select(rule => rule.Rule).Order());
        Assert.Equal([2d], rules.Single(rule => rule.Rule is "Min").Arguments);
        Assert.Empty(rules.Single(rule => rule.Rule is "Required").Arguments);
    }

    [Fact]
    public void Describe_WhenAnAttributeIsGeneric_ReportsTheRuleWithoutTheGenericArity()
    {
        IReadOnlyDictionary<string, IReadOnlyList<ValidationRuleDescription>> rules =
            new ValidationRuleDescriber().Describe<DescriberGenericRequest>();

        Assert.Equal("Enum", Assert.Single(rules["color"]).Rule);
        Assert.Equal("CustomRule", Assert.Single(rules["alias"]).Rule);
    }

    [Fact]
    public void Describe_WhenCalledTwice_ReturnsTheCachedDescription()
    {
        ValidationRuleDescriber describer = new();

        Assert.Same(describer.Describe<DescriberSignupRequest>(), describer.Describe<DescriberSignupRequest>());
    }

    [Fact]
    public void Describe_WhenTwoPropertiesDescribeAsOneField_ThrowsNamingBoth()
    {
        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
            () => new ValidationRuleDescriber().Describe<DescriberConflictRequest>()
        );

        Assert.Contains("DescriberConflictRequest.Email", exception.Message);
        Assert.Contains("DescriberConflictRequest.ContactEmail", exception.Message);
    }

    [Fact]
    public void Describe_WhenAPropertyRedeclaresABaseProperty_DescribesTheDerivedOneWithTheBaseRules()
    {
        IReadOnlyDictionary<string, IReadOnlyList<ValidationRuleDescription>> rules =
            new ValidationRuleDescriber().Describe<DescriberDerivedRequest>();

        Assert.Equal(["Max", "Required"], Assert.Single(rules).Value.Select(rule => rule.Rule).Order());
    }

    [Fact]
    public void Describe_WhenAValidatorDeclaresRules_DescribesOnlyTheAttributes()
    {
        IReadOnlyDictionary<string, IReadOnlyList<ValidationRuleDescription>> rules =
            new ValidationRuleDescriber().Describe<DescriberFluentRequest>();

        Assert.Equal("name", Assert.Single(rules).Key);
    }

    [Fact]
    public async Task Describe_WhenResolvedFromTheContainer_IsTheRegisteredDescriber()
    {
        await using ServiceProvider provider = new ServiceCollection()
            .AddSingleton<IMessageResolver, EchoMessageResolver>()
            .AddAspNetValidation([])
            .BuildServiceProvider();

        IValidationRuleDescriber describer = provider.GetRequiredService<IValidationRuleDescriber>();

        Assert.Same(describer, provider.GetRequiredService<IValidationRuleDescriber>());
        Assert.Contains("username", describer.Describe<DescriberSignupRequest>().Keys);
    }
}
