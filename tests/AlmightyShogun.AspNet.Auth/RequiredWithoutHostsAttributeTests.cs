using System.ComponentModel.DataAnnotations;

namespace AlmightyShogun.AspNet.Auth.Tests;

public sealed class RequiredWithoutHostsAttributeTests
{
    private static readonly Dictionary<string, string> _hosts = new() { ["api.example.com"] = "api" };

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void IsValid_WhenHostsIsEmptyAndDefaultAppIsBlank_FailsForDefaultApp(string? defaultApp)
    {
        ValidationResult result = Assert.Single(Validate(TestConfiguration.Options with { DefaultApp = defaultApp }));

        Assert.Equal(
            "Auth:DefaultApp must be set when Auth:Hosts is empty, because every token carries an audience and it is always validated.",
            result.ErrorMessage
        );
        Assert.Equal(["DefaultApp"], result.MemberNames);
    }

    [Fact]
    public void IsValid_WhenHostsIsEmptyAndDefaultAppIsSet_Passes()
    {
        Assert.Empty(Validate(TestConfiguration.Options));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("api")]
    public void IsValid_WhenHostsHasEntries_PassesWhateverDefaultApp(string? defaultApp)
    {
        Assert.Empty(Validate(TestConfiguration.Options with { DefaultApp = defaultApp, Hosts = _hosts }));
    }

    [Fact]
    public void IsValid_WhenTheObjectIsNotAuthOptions_Passes()
    {
        ValidationContext context = new(new object()) { MemberName = nameof(AuthOptions.DefaultApp) };

        Assert.Same(ValidationResult.Success, new RequiredWithoutHostsAttribute().GetValidationResult(null, context));
    }

    private static List<ValidationResult> Validate(AuthOptions options)
    {
        List<ValidationResult> results = [];

        Validator.TryValidateObject(options, new ValidationContext(options), results, true);

        return results;
    }
}
