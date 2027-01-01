using System.ComponentModel.DataAnnotations;

namespace AlmightyShogun.AspNet.MaintenanceMode.Tests;

public sealed class PathPrefixListAttributeTests
{
    [Fact]
    public void IsValid_WhenNoPrefixIsTheRoot_ReturnsSuccess()
    {
        Assert.Empty(Validate(new MaintenanceOptions { AllowedPathPrefixes = ["/api", "/health/", ""] }));
    }

    [Theory]
    [InlineData("/")]
    [InlineData("//")]
    [InlineData(" / ")]
    public void IsValid_WhenAPrefixIsTheRoot_ReturnsAnErrorForTheMember(string prefix)
    {
        ValidationResult result = Assert.Single(Validate(new MaintenanceOptions { AllowedPathPrefixes = ["/api", prefix] }));

        Assert.Equal([nameof(MaintenanceOptions.AllowedPathPrefixes)], result.MemberNames);
    }

    private static List<ValidationResult> Validate(MaintenanceOptions options)
    {
        List<ValidationResult> results = [];

        Validator.TryValidateObject(options, new ValidationContext(options), results, true);

        return results;
    }
}
