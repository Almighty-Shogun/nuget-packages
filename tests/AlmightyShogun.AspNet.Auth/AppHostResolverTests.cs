using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace AlmightyShogun.AspNet.Auth.Tests;

public sealed class AppHostResolverTests
{
    private static readonly AuthOptions _scoped = TestConfiguration.Options with
    {
        LocalhostApp = "local",
        Hosts = new Dictionary<string, string>
        {
            ["api.example.com"] = "api",
            ["admin.example.com"] = "admin"
        }
    };

    [Fact]
    public void TryResolve_WhenScopingIsOff_ReturnsTrueWithoutAnApp()
    {
        bool resolved = Resolver(TestConfiguration.Options, "unknown.example.com").TryResolve(out string? app);

        Assert.True(resolved);
        Assert.Null(app);
    }

    [Fact]
    public void TryResolve_WhenScopingIsOffAndNoRequestIsInFlight_ReturnsTrueWithoutAnApp()
    {
        bool resolved = Resolver(TestConfiguration.Options, null).TryResolve(out string? app);

        Assert.True(resolved);
        Assert.Null(app);
    }

    [Theory]
    [InlineData("api.example.com", "api")]
    [InlineData("ADMIN.Example.com", "admin")]
    [InlineData("localhost", "local")]
    [InlineData("127.0.0.1", "local")]
    [InlineData("[::1]", "local")]
    public void TryResolve_WhenTheRequestHostMapsToAnApp_ReturnsIt(string host, string expectedApp)
    {
        bool resolved = Resolver(_scoped, host).TryResolve(out string? app);

        Assert.True(resolved);
        Assert.Equal(expectedApp, app);
    }

    [Theory]
    [InlineData("unknown.example.com")]
    [InlineData("api.example.com.evil.test")]
    [InlineData("192.168.1.10")]
    public void TryResolve_WhenTheRequestHostMapsToNoApp_ReturnsFalseAndIgnoresDefaultApp(string host)
    {
        bool resolved = Resolver(_scoped, host).TryResolve(out string? app);

        Assert.False(resolved);
        Assert.Null(app);
    }

    [Fact]
    public void TryResolve_WhenScopingIsOnAndNoRequestIsInFlight_ReturnsFalse()
    {
        Assert.False(Resolver(_scoped, null).TryResolve(out string? app));
        Assert.Null(app);
    }

    [Fact]
    public void TryResolve_WhenCalledTwiceInOneRequest_ReturnsTheAppResolvedFirst()
    {
        DefaultHttpContext httpContext = HttpContext("api.example.com");
        AppHostResolver resolver = ResolverFor(_scoped, httpContext);

        resolver.TryResolve(out string? first);
        httpContext.Request.Host = new HostString("admin.example.com");
        resolver.TryResolve(out string? second);

        Assert.Equal("api", first);
        Assert.Equal("api", second);
    }

    [Fact]
    public void Resolve_WhenScopingIsOff_ReturnsNull()
    {
        Assert.Null(Resolver(TestConfiguration.Options, "unknown.example.com").Resolve());
    }

    [Fact]
    public void Resolve_WhenTheRequestHostMapsToAnApp_ReturnsIt()
    {
        Assert.Equal("admin", Resolver(_scoped, "admin.example.com").Resolve());
    }

    [Fact]
    public void Resolve_WhenTheRequestHostMapsToNoApp_ThrowsUnknownAppExceptionWithTheHost()
    {
        var exception = Assert.Throws<UnknownAppException>(() => Resolver(_scoped, "unknown.example.com").Resolve());

        Assert.Equal("unknown.example.com", exception.Host);
    }

    [Fact]
    public void Resolve_WhenScopingIsOnAndNoRequestIsInFlight_ThrowsUnknownAppExceptionWithoutAHost()
    {
        var exception = Assert.Throws<UnknownAppException>(() => Resolver(_scoped, null).Resolve());

        Assert.Null(exception.Host);
    }

    [Theory]
    [InlineData("api.example.com", "api")]
    [InlineData("Api.Example.Com", "api")]
    [InlineData("localhost", "local")]
    [InlineData("LOCALHOST", "local")]
    [InlineData("127.0.0.1", "local")]
    [InlineData("127.0.0.2", "local")]
    [InlineData("::1", "local")]
    public void TryResolveAppFromHost_WhenTheHostMapsToAnApp_ReturnsIt(string host, string expectedApp)
    {
        bool resolved = Resolver(_scoped, null).TryResolveAppFromHost(host, out string app);

        Assert.True(resolved);
        Assert.Equal(expectedApp, app);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("unknown.example.com")]
    [InlineData("localhost.example.com")]
    [InlineData("10.0.0.1")]
    public void TryResolveAppFromHost_WhenTheHostIsBlankOrUnknown_ReturnsFalseWithAnEmptyApp(string? host)
    {
        bool resolved = Resolver(_scoped, null).TryResolveAppFromHost(host, out string app);

        Assert.False(resolved);
        Assert.Equal(string.Empty, app);
    }

    [Theory]
    [InlineData("localhost")]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    public void TryResolveAppFromHost_WhenLocalhostAppIsNotSet_RefusesALocalHost(string host)
    {
        AppHostResolver resolver = Resolver(_scoped with { LocalhostApp = null }, null);

        Assert.False(resolver.TryResolveAppFromHost(host, out string app));
        Assert.Equal(string.Empty, app);
    }

    [Fact]
    public void TryResolveAppFromHost_WhenLocalhostIsMapped_PrefersTheMapping()
    {
        AuthOptions options = _scoped with { Hosts = new Dictionary<string, string> { ["localhost"] = "admin" } };

        Assert.True(Resolver(options, null).TryResolveAppFromHost("localhost", out string app));
        Assert.Equal("admin", app);
    }

    [Fact]
    public void TryResolveAppFromHost_WhenScopingIsOff_StillAppliesLocalhostApp()
    {
        AppHostResolver resolver = Resolver(TestConfiguration.Options with { LocalhostApp = "local" }, null);

        Assert.True(resolver.TryResolveAppFromHost("localhost", out string app));
        Assert.Equal("local", app);
        Assert.False(resolver.TryResolveAppFromHost("api.example.com", out _));
    }

    [Fact]
    public void ResolveAppFromHost_WhenTheHostMapsToAnApp_ReturnsIt()
    {
        Assert.Equal("admin", Resolver(_scoped, null).ResolveAppFromHost("admin.example.com"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("unknown.example.com")]
    public void ResolveAppFromHost_WhenTheHostIsBlankOrUnknown_ThrowsUnknownAppExceptionWithTheHost(string? host)
    {
        var exception = Assert.Throws<UnknownAppException>(() => Resolver(_scoped, null).ResolveAppFromHost(host));

        Assert.Equal(host, exception.Host);
    }

    private static AppHostResolver Resolver(AuthOptions options, string? requestHost)
        => ResolverFor(options, requestHost is null ? null : HttpContext(requestHost));

    private static AppHostResolver ResolverFor(AuthOptions options, HttpContext? httpContext)
        => new(Options.Create(options), new HttpContextAccessor { HttpContext = httpContext });

    private static DefaultHttpContext HttpContext(string host)
    {
        DefaultHttpContext httpContext = new();

        httpContext.Request.Host = new HostString(host);

        return httpContext;
    }
}
