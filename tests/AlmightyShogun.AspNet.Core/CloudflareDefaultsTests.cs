using System.Net;
using System.Net.Sockets;

namespace AlmightyShogun.AspNet.Core.Tests;

public sealed class CloudflareDefaultsTests
{
    [Fact]
    public void ClientIpHeader_WhenRead_IsTheCloudflareConnectingIpHeader()
    {
        Assert.Equal("CF-Connecting-IP", CloudflareDefaults.ClientIpHeader);
    }

    [Theory]
    [InlineData("173.245.48.1")]
    [InlineData("104.16.0.1")]
    [InlineData("131.0.75.255")]
    [InlineData("2606:4700::1")]
    [InlineData("2a06:98c7:ffff::1")]
    public void Networks_WhenACloudflareAddressIsChecked_ContainsIt(string address)
    {
        IPAddress ipAddress = IPAddress.Parse(address);

        Assert.Contains(CloudflareDefaults.Networks, network => network.Contains(ipAddress));
    }

    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("10.0.0.1")]
    [InlineData("8.8.8.8")]
    [InlineData("::1")]
    public void Networks_WhenAnotherAddressIsChecked_DoesNotContainIt(string address)
    {
        IPAddress ipAddress = IPAddress.Parse(address);

        Assert.DoesNotContain(CloudflareDefaults.Networks, network => network.Contains(ipAddress));
    }

    [Fact]
    public void Networks_WhenRead_HoldsThe15IPv4And7IPv6Ranges()
    {
        Assert.Equal(15, CloudflareDefaults.Networks.Count(network => network.BaseAddress.AddressFamily is AddressFamily.InterNetwork));
        Assert.Equal(7, CloudflareDefaults.Networks.Count(network => network.BaseAddress.AddressFamily is AddressFamily.InterNetworkV6));
    }
}
