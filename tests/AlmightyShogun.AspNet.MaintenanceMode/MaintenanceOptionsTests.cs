using System.ComponentModel.DataAnnotations;

namespace AlmightyShogun.AspNet.MaintenanceMode.Tests;

public sealed class MaintenanceOptionsTests
{
    [Fact]
    public void Constructor_WhenNothingIsSet_UsesTheDocumentedDefaults()
    {
        MaintenanceOptions options = new();

        Assert.Null(options.DefaultMessage);
        Assert.False(options.AutoDisableWhenExpired);
        Assert.True(options.RedirectBlockedRequests);
        Assert.Equal("/maintenance", options.MaintenancePath);
        Assert.Empty(options.AllowedPaths);
        Assert.Empty(options.AllowedIpAddresses);
        Assert.Empty(options.AllowedPathPrefixes);
    }

    [Theory]
    [InlineData("/maintenance")]
    [InlineData("status/")]
    [InlineData("/status/page")]
    public void MaintenancePath_WhenItIsAPath_IsValid(string path)
    {
        Assert.Empty(Validate(new MaintenanceOptions { MaintenancePath = path }));
    }

    [Theory]
    [InlineData("/main tenance")]
    [InlineData("/maintenance ")]
    [InlineData("/maintenance?x=1")]
    [InlineData("/maintenance#top")]
    public void MaintenancePath_WhenItHasWhitespaceAQueryOrAFragment_IsInvalid(string path)
    {
        ValidationResult result = Assert.Single(Validate(new MaintenanceOptions { MaintenancePath = path }));

        Assert.Equal([nameof(MaintenanceOptions.MaintenancePath)], result.MemberNames);
    }

    private static List<ValidationResult> Validate(MaintenanceOptions options)
    {
        List<ValidationResult> results = [];

        Validator.TryValidateObject(options, new ValidationContext(options), results, true);

        return results;
    }
}
