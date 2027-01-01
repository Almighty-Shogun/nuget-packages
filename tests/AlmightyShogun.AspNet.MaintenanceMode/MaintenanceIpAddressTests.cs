using System.Net;

namespace AlmightyShogun.AspNet.MaintenanceMode.Tests;

public sealed class MaintenanceIpAddressTests
{
    [Theory]
    [InlineData("0.0.0.0")]
    [InlineData("10.0.0.1")]
    [InlineData("127.0.0.1")]
    [InlineData("192.168.1.10")]
    [InlineData("255.255.255.255")]
    public void TryParse_WhenTheEntryIsACanonicalIpv4Address_ReturnsThatAddress(string entry)
    {
        Assert.True(MaintenanceIpAddress.TryParse(entry, out IPAddress? address));
        Assert.Equal(IPAddress.Parse(entry), address);
    }

    [Theory]
    [InlineData("10")]
    [InlineData("10.1")]
    [InlineData("192.168.1")]
    [InlineData("010.0.0.1")]
    [InlineData("10.0.0.01")]
    [InlineData("0x0A.0.0.1")]
    [InlineData("10.0.0.0010")]
    [InlineData("4294967295")]
    [InlineData(" 10.0.0.1")]
    public void TryParse_WhenTheEntryIsANonCanonicalIpv4Form_ReturnsFalse(string entry)
    {
        Assert.False(MaintenanceIpAddress.TryParse(entry, out IPAddress? address));
        Assert.Null(address);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("localhost")]
    [InlineData("10.0.0.256")]
    [InlineData("10.0.0.0/8")]
    [InlineData("2001:db8::/32")]
    [InlineData("10.0.0.1-10.0.0.9")]
    public void TryParse_WhenTheEntryIsNotASingleAddress_ReturnsFalse(string? entry)
    {
        Assert.False(MaintenanceIpAddress.TryParse(entry, out _));
    }

    [Theory]
    [InlineData("::1")]
    [InlineData("2001:db8::1")]
    [InlineData("2001:DB8::1")]
    [InlineData("2001:0db8:0000:0000:0000:0000:0000:0001")]
    [InlineData("fe80::1%3")]
    public void TryParse_WhenTheEntryIsAnIpv6Address_ReturnsThatAddress(string entry)
    {
        Assert.True(MaintenanceIpAddress.TryParse(entry, out IPAddress? address));
        Assert.Equal(IPAddress.Parse(entry), address);
    }

    [Theory]
    [InlineData("::1%")]
    [InlineData("fe80::1%0")]
    [InlineData("fe80::1%no-such-interface")]
    public void TryParse_WhenTheScopeDoesNotResolve_ReturnsFalse(string entry)
    {
        Assert.False(MaintenanceIpAddress.TryParse(entry, out IPAddress? address));
        Assert.Null(address);
    }

    [Theory]
    [InlineData("::ffff:10.0.0.1")]
    [InlineData("::ffff:a00:1")]
    public void TryParse_WhenTheEntryIsAnIpv4MappedIpv6Address_ReturnsTheIpv4Address(string entry)
    {
        Assert.True(MaintenanceIpAddress.TryParse(entry, out IPAddress? address));
        Assert.Equal(IPAddress.Parse("10.0.0.1"), address);
    }

    [Fact]
    public void FindInvalid_WhenEntriesAreMixed_ReturnsOnlyTheInvalidOnesInOrder()
    {
        IReadOnlyList<string?> invalid = MaintenanceIpAddress.FindInvalid(["10.0.0.1", "10.1", "::1", null, "10.0.0.0/8"]);

        Assert.Equal(["10.1", null, "10.0.0.0/8"], invalid);
    }

    [Fact]
    public void Describe_WhenGivenEntries_QuotesAndJoinsThem()
    {
        Assert.Equal("'10.1', '10.0.0.0/8'", MaintenanceIpAddress.Describe(["10.1", "10.0.0.0/8"]));
    }
}
