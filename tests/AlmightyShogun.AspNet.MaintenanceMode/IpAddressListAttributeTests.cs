using System.ComponentModel.DataAnnotations;

namespace AlmightyShogun.AspNet.MaintenanceMode.Tests;

public sealed class IpAddressListAttributeTests
{
    [Fact]
    public void IsValid_WhenEveryEntryIsASingleAddress_ReturnsSuccess()
    {
        Assert.Empty(Validate(new MaintenanceOptions { AllowedIpAddresses = ["10.0.0.1", "::1", "fe80::1%3"] }));
    }

    [Theory]
    [InlineData("10.1")]
    [InlineData("10.0.0.0/8")]
    [InlineData("010.0.0.1")]
    [InlineData("not-an-address")]
    [InlineData("fe80::1%no-such-interface")]
    public void IsValid_WhenAnEntryIsNotASingleAddress_NamesTheEntryAndTheMember(string entry)
    {
        ValidationResult result = Assert.Single(Validate(new MaintenanceOptions { AllowedIpAddresses = ["10.0.0.1", entry] }));

        Assert.Equal([nameof(MaintenanceOptions.AllowedIpAddresses)], result.MemberNames);
        Assert.Contains($"'{entry}'", result.ErrorMessage);
        Assert.DoesNotContain("'10.0.0.1'", result.ErrorMessage);
    }

    private static List<ValidationResult> Validate(MaintenanceOptions options)
    {
        List<ValidationResult> results = [];

        Validator.TryValidateObject(options, new ValidationContext(options), results, true);

        return results;
    }
}
