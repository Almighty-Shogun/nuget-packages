using System.Net;
using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.Core.Tests;

public sealed class HttpContextExtensionsTests
{
    private const string _firefoxOnLinux = "Mozilla/5.0 (X11; Linux x86_64; rv:121.0) Gecko/20100101 Firefox/121.0";

    [Fact]
    public void GetClientContext_WhenCalled_ReturnsTheIpAddressAndUserAgent()
    {
        DefaultHttpContext httpContext = Context("203.0.113.7", _firefoxOnLinux);

        ClientContext clientContext = httpContext.GetClientContext();

        Assert.Equal(new ClientContext { IpAddress = "203.0.113.7", UserAgent = _firefoxOnLinux }, clientContext);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void GetClientContext_WhenTheUserAgentIsMissingOrBlank_ReturnsANullUserAgent(string? header)
    {
        DefaultHttpContext httpContext = Context("203.0.113.7", header);

        Assert.Null(httpContext.GetClientContext().UserAgent);
    }

    [Fact]
    public void GetClientContext_WhenThereIsNoRemoteAddress_ReturnsANullIpAddress()
    {
        DefaultHttpContext httpContext = Context(null, _firefoxOnLinux);

        Assert.Null(httpContext.GetClientContext().IpAddress);
    }

    [Fact]
    public void GetClientContext_WhenCalledTwice_ReturnsTheCachedContext()
    {
        DefaultHttpContext httpContext = Context("203.0.113.7", _firefoxOnLinux);

        ClientContext first = httpContext.GetClientContext();

        httpContext.Request.Headers.UserAgent = "changed";
        httpContext.Connection.RemoteIpAddress = IPAddress.Parse("198.51.100.1");

        Assert.Same(first, httpContext.GetClientContext());
    }

    [Fact]
    public void SetClientContext_WhenAContextWasCached_ReplacesIt()
    {
        DefaultHttpContext httpContext = Context("203.0.113.7", _firefoxOnLinux);
        ClientContext replacement = new() { IpAddress = "198.51.100.1", UserAgent = null };

        httpContext.GetClientContext();
        httpContext.SetClientContext(replacement);

        Assert.Same(replacement, httpContext.GetClientContext());
    }

    [Fact]
    public void SetClientContext_WhenNoContextWasCached_IsReturnedByGetClientContext()
    {
        DefaultHttpContext httpContext = Context("203.0.113.7", _firefoxOnLinux);
        ClientContext replacement = new() { IpAddress = "198.51.100.1", UserAgent = "custom" };

        httpContext.SetClientContext(replacement);

        Assert.Same(replacement, httpContext.GetClientContext());
    }

    [Theory]
    [InlineData("203.0.113.7", "203.0.113.7")]
    [InlineData("::ffff:203.0.113.7", "203.0.113.7")]
    [InlineData("2001:db8::1", "2001:db8::1")]
    [InlineData("::1", "::1")]
    public void GetIpAddress_WhenTheRemoteAddressIsSet_ReturnsItWithMappedAddressesInIPv4Form(string remoteAddress, string expected)
    {
        DefaultHttpContext httpContext = Context(remoteAddress, null);

        Assert.Equal(expected, httpContext.GetIpAddress());
    }

    [Fact]
    public void GetIpAddress_WhenThereIsNoRemoteAddress_ReturnsNull()
    {
        DefaultHttpContext httpContext = Context(null, null);

        Assert.Null(httpContext.GetIpAddress());
    }

    [Fact]
    public void GetUserAgent_WhenTheHeaderIsSet_ParsesIt()
    {
        DefaultHttpContext httpContext = Context(null, _firefoxOnLinux);

        Assert.Equal(UserAgent.Parse(_firefoxOnLinux), httpContext.GetUserAgent());
        Assert.Equal("Firefox 121", httpContext.GetUserAgent().Browser);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void GetUserAgent_WhenTheHeaderIsMissingOrBlank_ReturnsUnknownValues(string? header)
    {
        DefaultHttpContext httpContext = Context(null, header);

        Assert.Equal(new UserAgent { Browser = "Unknown", Os = "Unknown", Device = "Unknown", IsBot = false }, httpContext.GetUserAgent());
    }

    private static DefaultHttpContext Context(string? remoteAddress, string? userAgent)
    {
        DefaultHttpContext httpContext = new();

        if (remoteAddress is not null)
        {
            httpContext.Connection.RemoteIpAddress = IPAddress.Parse(remoteAddress);
        }

        if (userAgent is not null)
        {
            httpContext.Request.Headers.UserAgent = userAgent;
        }

        return httpContext;
    }
}
