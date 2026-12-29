using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.Auth.Tests;

public sealed class AuthOptionsTests
{
    [Fact]
    public void Constructor_WhenOnlyTheRequiredValuesAreSet_UsesTheDocumentedDefaults()
    {
        AuthOptions options = new() { Issuer = TestConfiguration.Issuer, Secret = TestConfiguration.Secret };

        Assert.Equal(60, options.AccessTokenMinutes);
        Assert.Equal(30, options.RefreshTokenDays);
        Assert.Equal(30, options.ClockSkewSeconds);
        Assert.Null(options.DefaultApp);
        Assert.Null(options.LocalhostApp);
        Assert.Equal(SameSiteMode.Lax, options.SameSite);
        Assert.Empty(options.Hosts);
    }

    [Fact]
    public void ValidAudiences_WhenHostsIsEmpty_ContainsTheDefaultApp()
    {
        Assert.Equal(["api"], TestConfiguration.Options.ValidAudiences);
    }

    [Fact]
    public void ValidAudiences_WhenEverySourceIsSet_ContainsEachAudienceOnce()
    {
        AuthOptions options = TestConfiguration.Options with
        {
            LocalhostApp = "local",
            Hosts = new Dictionary<string, string>
            {
                ["api.example.com"] = "api",
                ["admin.example.com"] = "admin",
                ["backoffice.example.com"] = "admin"
            }
        };

        Assert.Equal(["api", "local", "admin"], options.ValidAudiences);
    }

    [Fact]
    public void ValidAudiences_WhenHostsIsSetWithoutDefaultApp_ContainsTheHostAudiences()
    {
        AuthOptions options = TestConfiguration.Options with
        {
            DefaultApp = null,
            Hosts = new Dictionary<string, string> { ["admin.example.com"] = "admin" }
        };

        Assert.Equal(["admin"], options.ValidAudiences);
    }

    [Fact]
    public void ValidAudiences_WhenLocalhostAppIsSetWithoutHosts_ContainsIt()
    {
        AuthOptions options = TestConfiguration.Options with { LocalhostApp = "local" };

        Assert.Equal(["api", "local"], options.ValidAudiences);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidAudiences_WhenHostsIsEmptyAndDefaultAppIsBlank_Throws(string? defaultApp)
    {
        AuthOptions options = TestConfiguration.Options with { DefaultApp = defaultApp, LocalhostApp = "local" };

        var exception = Assert.Throws<InvalidOperationException>(() => options.ValidAudiences);

        Assert.StartsWith("Auth:DefaultApp must be set when Auth:Hosts is empty", exception.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidAudiences_WhenAHostHasABlankAudience_Throws(string audience)
    {
        AuthOptions options = TestConfiguration.Options with
        {
            Hosts = new Dictionary<string, string> { ["api.example.com"] = "api", ["admin.example.com"] = audience }
        };

        var exception = Assert.Throws<InvalidOperationException>(() => options.ValidAudiences);

        Assert.Equal("Auth:Hosts entry 'admin.example.com' has no audience value.", exception.Message);
    }

    [Fact]
    public void IsScoped_WhenHostsIsEmpty_ReturnsFalse()
    {
        Assert.False(TestConfiguration.Options.IsScoped());
    }

    [Fact]
    public void IsScoped_WhenHostsHasEntries_ReturnsTrue()
    {
        AuthOptions options = TestConfiguration.Options with { Hosts = new Dictionary<string, string> { ["api.example.com"] = "api" } };

        Assert.True(options.IsScoped());
    }
}
