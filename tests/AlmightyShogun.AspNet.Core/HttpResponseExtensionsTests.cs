using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.Core.Tests;

public sealed class HttpResponseExtensionsTests
{
    [Fact]
    public void DeleteCookies_WhenNamesAreGiven_ExpiresEachCookie()
    {
        HttpResponse response = new DefaultHttpContext().Response;

        response.DeleteCookies("session", "refresh");

        string[] cookies = response.Headers.SetCookie.ToArray()!;

        Assert.Equal(2, cookies.Length);
        Assert.StartsWith("session=;", cookies[0]);
        Assert.StartsWith("refresh=;", cookies[1]);
        Assert.All(cookies, cookie => Assert.Contains("expires=Thu, 01 Jan 1970 00:00:00 GMT", cookie));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void DeleteCookies_WhenANameIsBlank_SkipsIt(string? blankName)
    {
        HttpResponse response = new DefaultHttpContext().Response;

        response.DeleteCookies(blankName!, "session");

        string cookie = Assert.Single(response.Headers.SetCookie.ToArray())!;

        Assert.StartsWith("session=;", cookie);
    }

    [Fact]
    public void DeleteCookies_WhenNoNameIsGiven_AddsNoHeader()
    {
        HttpResponse response = new DefaultHttpContext().Response;

        response.DeleteCookies();

        Assert.False(response.Headers.ContainsKey("Set-Cookie"));
    }
}
