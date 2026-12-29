using System.ComponentModel.DataAnnotations;

namespace AlmightyShogun.AspNet.Auth.Tests;

public sealed class HostAudiencesAttributeTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void IsValid_WhenAHostHasABlankAudience_FailsForHosts(string? audience)
    {
        AuthOptions options = TestConfiguration.Options with
        {
            Hosts = new Dictionary<string, string> { ["api.example.com"] = "api", ["admin.example.com"] = audience! }
        };

        ValidationResult result = Assert.Single(Validate(options));

        Assert.Equal("Every Auth:Hosts entry must have an audience value.", result.ErrorMessage);
        Assert.Equal(["Hosts"], result.MemberNames);
    }

    [Fact]
    public void IsValid_WhenEveryHostHasAnAudience_Passes()
    {
        AuthOptions options = TestConfiguration.Options with
        {
            Hosts = new Dictionary<string, string> { ["api.example.com"] = "api", ["admin.example.com"] = "admin" }
        };

        Assert.Empty(Validate(options));
    }

    [Fact]
    public void IsValid_WhenHostsIsEmpty_Passes()
    {
        Assert.Empty(Validate(TestConfiguration.Options));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(42)]
    public void IsValid_WhenTheValueIsNotAHostDictionary_Passes(object? value)
    {
        ValidationContext context = new(TestConfiguration.Options) { MemberName = nameof(AuthOptions.Hosts) };

        Assert.Same(ValidationResult.Success, new HostAudiencesAttribute().GetValidationResult(value, context));
    }

    [Fact]
    public void IsValid_WhenTheValueIsADictionaryOfAnotherType_Passes()
    {
        ValidationContext context = new(TestConfiguration.Options) { MemberName = nameof(AuthOptions.Hosts) };
        Dictionary<string, int> value = new() { ["api.example.com"] = 0 };

        Assert.Same(ValidationResult.Success, new HostAudiencesAttribute().GetValidationResult(value, context));
    }

    private static List<ValidationResult> Validate(AuthOptions options)
    {
        List<ValidationResult> results = [];

        Validator.TryValidateObject(options, new ValidationContext(options), results, true);

        return results;
    }
}
