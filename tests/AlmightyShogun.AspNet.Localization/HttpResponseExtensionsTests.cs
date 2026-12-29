using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;

namespace AlmightyShogun.AspNet.Localization.Tests;

public sealed class HttpResponseExtensionsTests
{
    [Fact]
    public void GetContentLanguage_WhenTheHeaderIsSet_ReturnsIt()
    {
        HttpResponse response = new DefaultHttpContext().Response;

        response.Headers.ContentLanguage = "nl-BE";

        Assert.Equal("nl-BE", response.GetContentLanguage());
    }

    [Fact]
    public void GetContentLanguage_WhenTheHeaderHasSeveralValues_JoinsThemWithCommas()
    {
        HttpResponse response = new DefaultHttpContext().Response;

        response.Headers.Append("Content-Language", "nl");
        response.Headers.Append("Content-Language", "fr");

        Assert.Equal("nl,fr", response.GetContentLanguage());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void GetContentLanguage_WhenTheHeaderIsAbsentOrBlank_ReturnsNull(string? header)
    {
        HttpResponse response = new DefaultHttpContext().Response;

        if (header is not null)
        {
            response.Headers.ContentLanguage = header;
        }

        Assert.Null(response.GetContentLanguage());
    }

    [Theory]
    [InlineData("nl")]
    [InlineData("nl-BE, en")]
    public void TrySetContentLanguage_WhenTheResponseHasNotStarted_SetsTheHeader(string language)
    {
        HttpResponse response = new DefaultHttpContext().Response;

        bool set = response.TrySetContentLanguage(language);

        Assert.True(set);
        Assert.Equal(language, response.Headers.ContentLanguage.ToString());
    }

    [Fact]
    public void TrySetContentLanguage_WhenTheHeaderIsAlreadySet_ReplacesIt()
    {
        HttpResponse response = new DefaultHttpContext().Response;

        response.Headers.ContentLanguage = "fr";

        bool set = response.TrySetContentLanguage("nl");

        Assert.True(set);
        Assert.Equal("nl", response.Headers.ContentLanguage.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("nl\r\nSet-Cookie: x")]
    [InlineData("nl\0")]
    [InlineData("\tnl")]
    public void TrySetContentLanguage_WhenTheValueIsBlankOrHasAControlCharacter_LeavesTheHeaderUnset(string language)
    {
        HttpResponse response = new DefaultHttpContext().Response;

        bool set = response.TrySetContentLanguage(language);

        Assert.False(set);
        Assert.False(response.Headers.ContainsKey("Content-Language"));
    }

    [Fact]
    public void TrySetContentLanguage_WhenTheResponseHasStarted_LeavesTheHeaderUnset()
    {
        DefaultHttpContext context = new();

        context.Features.Set<IHttpResponseFeature>(new StartedResponseFeature());

        bool set = context.Response.TrySetContentLanguage("nl");

        Assert.False(set);
        Assert.False(context.Response.Headers.ContainsKey("Content-Language"));
    }
}
