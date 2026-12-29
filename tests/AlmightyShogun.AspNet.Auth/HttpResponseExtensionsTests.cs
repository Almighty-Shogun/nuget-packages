using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Microsoft.Extensions.DependencyInjection;
using SetCookieHeaderValue = Microsoft.Net.Http.Headers.SetCookieHeaderValue;

namespace AlmightyShogun.AspNet.Auth.Tests;

public sealed class HttpResponseExtensionsTests
{
    [Fact]
    public void SetRefreshTokenCookie_WhenCalled_WritesASecureHttpOnlyRootCookie()
    {
        HttpResponse response = Response(SameSiteMode.Lax);

        response.SetRefreshTokenCookie("token-value", 30);

        SetCookieHeaderValue cookie = SingleCookie(response);

        Assert.Equal(CookieNames.RefreshToken, cookie.Name.Value);
        Assert.Equal("token-value", cookie.Value.Value);
        Assert.Equal("/", cookie.Path.Value);
        Assert.True(cookie.HttpOnly);
        Assert.True(cookie.Secure);
    }

    [Theory]
    [InlineData(SameSiteMode.Lax, "lax")]
    [InlineData(SameSiteMode.Strict, "strict")]
    [InlineData(SameSiteMode.None, "none")]
    public void SetRefreshTokenCookie_WhenSameSiteIsConfigured_AppliesItAndStaysSecure(SameSiteMode sameSite, string expected)
    {
        HttpResponse response = Response(sameSite);

        response.SetRefreshTokenCookie("token-value", 30);

        string header = response.Headers.SetCookie.ToString();

        Assert.Contains($"samesite={expected}", header);
        Assert.Contains("secure", header);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(30)]
    [InlineData(365)]
    public void SetRefreshTokenCookie_WhenDaysIsInRange_ExpiresThatManyDaysAfterTheRegisteredClockTime(int days)
    {
        HttpResponse response = Response(SameSiteMode.Lax);

        response.SetRefreshTokenCookie("token-value", days);

        Assert.Equal(TestConfiguration.Now.AddDays(days), SingleCookie(response).Expires);
    }

    [Fact]
    public void SetRefreshTokenCookie_WhenNoTimeProviderIsRegistered_UsesTheSystemClock()
    {
        HttpResponse response = Response(SameSiteMode.Lax, null);

        // Without a registered clock the system clock applies, so the expiry is bounded by it. Cookies keep whole seconds.
        DateTimeOffset before = DateTimeOffset.UtcNow.AddSeconds(-1);

        response.SetRefreshTokenCookie("token-value", 30);

        DateTimeOffset after = DateTimeOffset.UtcNow.AddSeconds(1);

        Assert.InRange(Assert.NotNull(SingleCookie(response).Expires), before.AddDays(30), after.AddDays(30));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(366)]
    public void SetRefreshTokenCookie_WhenDaysIsOutOfRange_ThrowsArgumentOutOfRangeException(int days)
    {
        HttpResponse response = Response(SameSiteMode.Lax);

        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => response.SetRefreshTokenCookie("token-value", days));

        Assert.Equal("days", exception.ParamName);
        Assert.Equal(0, response.Headers.SetCookie.Count);
    }

    [Theory]
    [InlineData(SameSiteMode.Lax, "lax")]
    [InlineData(SameSiteMode.Strict, "strict")]
    [InlineData(SameSiteMode.None, "none")]
    public void DeleteAuthCookies_WhenCalled_ExpiresTheRefreshTokenCookieWithTheSameAttributes(SameSiteMode sameSite, string expected)
    {
        HttpResponse response = Response(sameSite);

        response.DeleteAuthCookies();

        SetCookieHeaderValue cookie = SingleCookie(response);

        Assert.Equal(CookieNames.RefreshToken, cookie.Name.Value);
        Assert.Equal(string.Empty, cookie.Value.Value);
        Assert.Equal("/", cookie.Path.Value);
        Assert.True(cookie.Secure);
        Assert.True(cookie.Expires < DateTimeOffset.UtcNow);
        Assert.Contains($"samesite={expected}", response.Headers.SetCookie.ToString());
    }

    private static HttpResponse Response(SameSiteMode sameSite) => Response(sameSite, new FakeTimeProvider(TestConfiguration.Now));

    private static HttpResponse Response(SameSiteMode sameSite, TimeProvider? timeProvider)
    {
        ServiceCollection services = new();

        services.AddSingleton(Options.Create(TestConfiguration.Options with { SameSite = sameSite }));

        if (timeProvider is not null)
        {
            services.AddSingleton(timeProvider);
        }

        DefaultHttpContext httpContext = new() { RequestServices = services.BuildServiceProvider() };

        return httpContext.Response;
    }

    private static SetCookieHeaderValue SingleCookie(HttpResponse response)
        => SetCookieHeaderValue.Parse(Assert.Single(response.Headers.SetCookie.ToArray()));
}
