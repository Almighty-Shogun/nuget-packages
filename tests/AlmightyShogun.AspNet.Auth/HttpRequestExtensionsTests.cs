using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.Auth.Tests;

public sealed class HttpRequestExtensionsTests
{
    [Fact]
    public void TryGetRefreshTokenCookie_WhenTheCookieIsSet_ReturnsItsValue()
    {
        Assert.Equal("token-value", Request("other=1; refreshToken=token-value").TryGetRefreshTokenCookie());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("other=token-value")]
    [InlineData("refreshToken=")]
    [InlineData("refreshToken=%20%20")]
    public void TryGetRefreshTokenCookie_WhenTheCookieIsMissingOrBlank_ReturnsNull(string? cookieHeader)
    {
        Assert.Null(Request(cookieHeader).TryGetRefreshTokenCookie());
    }

    [Fact]
    public void GetRefreshTokenCookie_WhenTheCookieIsSet_ReturnsItsValue()
    {
        Assert.Equal("token-value", Request("refreshToken=token-value").GetRefreshTokenCookie());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("refreshToken=")]
    [InlineData("refreshToken=%20%20")]
    public void GetRefreshTokenCookie_WhenTheCookieIsMissingOrBlank_ThrowsMissingRefreshTokenException(string? cookieHeader)
    {
        Assert.Throws<MissingRefreshTokenException>(() => Request(cookieHeader).GetRefreshTokenCookie());
    }

    private static HttpRequest Request(string? cookieHeader)
    {
        DefaultHttpContext httpContext = new();

        if (cookieHeader is not null)
        {
            httpContext.Request.Headers.Cookie = cookieHeader;
        }

        return httpContext.Request;
    }
}
