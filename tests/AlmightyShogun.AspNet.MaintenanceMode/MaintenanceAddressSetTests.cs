using System.Net;

namespace AlmightyShogun.AspNet.MaintenanceMode.Tests;

public sealed class MaintenanceAddressSetTests
{
    [Fact]
    public void Contains_WhenTheSetIsEmpty_ReturnsFalse()
    {
        Assert.False(MaintenanceAddressSet.Empty.Contains(IPAddress.Loopback));
    }

    [Fact]
    public void Contains_WhenAnEntryIsInvalid_SkipsItAndKeepsTheValidOnes()
    {
        MaintenanceAddressSet set = new(["10.1", null, "not-an-address", "fe80::1%no-such-interface", "10.0.0.2"]);

        Assert.False(set.Contains(IPAddress.Parse("10.0.0.1")));
        Assert.False(set.Contains(IPAddress.Parse("fe80::1%3")));
        Assert.True(set.Contains(IPAddress.Parse("10.0.0.2")));
    }

    [Theory]
    [InlineData("10.0.0.1", "10.0.0.1", true)]
    [InlineData("10.0.0.1", "10.0.0.2", false)]
    [InlineData("10.0.0.1", "::ffff:10.0.0.1", true)]
    [InlineData("::ffff:10.0.0.1", "10.0.0.1", true)]
    [InlineData("::ffff:10.0.0.1", "::ffff:10.0.0.1", true)]
    [InlineData("2001:db8::1", "2001:db8::1", true)]
    [InlineData("2001:db8::1", "2001:db8::2", false)]
    [InlineData("fe80::1", "fe80::1", true)]
    [InlineData("fe80::1", "fe80::1%3", true)]
    [InlineData("fe80::1%3", "fe80::1%3", true)]
    [InlineData("fe80::1%3", "fe80::1%4", false)]
    [InlineData("fe80::1%3", "fe80::1", false)]
    public void Contains_WhenGivenAnAddress_MatchesByFamilyAndScope(string entry, string remote, bool expected)
    {
        MaintenanceAddressSet set = new([entry]);

        Assert.Equal(expected, set.Contains(IPAddress.Parse(remote)));
    }
}
