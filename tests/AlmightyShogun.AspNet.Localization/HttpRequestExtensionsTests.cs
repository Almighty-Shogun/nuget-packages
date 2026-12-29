using Microsoft.AspNetCore.Http;

namespace AlmightyShogun.AspNet.Localization.Tests;

public sealed class HttpRequestExtensionsTests
{
    [Theory]
    [InlineData("nl", new[] { "nl" })]
    [InlineData("nl, fr", new[] { "nl", "fr" })]
    [InlineData("nl;q=0.2, fr;q=0.9", new[] { "fr", "nl" })]
    [InlineData("fr;q=0.5, de, en;q=0.8", new[] { "de", "en", "fr" })]
    [InlineData("nl-BE, nl;q=0.9, en;q=0.1", new[] { "nl-BE", "nl", "en" })]
    public void GetAcceptLanguages_WhenTheHeaderHasQualities_OrdersByQualityCountingAMissingOneAsOne(string header, string[] expected)
    {
        HttpRequest request = Request(header);

        Assert.Equal(expected, request.GetAcceptLanguages());
    }

    [Theory]
    [InlineData("*, nl", new[] { "nl" })]
    [InlineData("nl, fr;q=0", new[] { "nl" })]
    [InlineData("nl, fr;q=0.0", new[] { "nl" })]
    [InlineData("en_US, nl", new[] { "nl" })]
    [InlineData("e, english, nl", new[] { "nl" })]
    [InlineData("nl-, nl-a, fr", new[] { "fr" })]
    [InlineData("nl-abcdefghi, fr", new[] { "fr" })]
    public void GetAcceptLanguages_WhenAnEntryIsAWildcardRefusedOrMalformed_ExcludesIt(string header, string[] expected)
    {
        HttpRequest request = Request(header);

        Assert.Equal(expected, request.GetAcceptLanguages());
    }

    [Theory]
    [InlineData("../../etc, nl")]
    [InlineData("..\\secrets, nl")]
    [InlineData("nl/../../etc, nl")]
    public void GetAcceptLanguages_WhenAnEntryHoldsAPath_ReturnsNoPathCharacters(string header)
    {
        IReadOnlyList<string> languages = Request(header).GetAcceptLanguages();

        // The header parser may salvage a token from a path ("../../etc" yields "etc"); a path itself never comes through.
        Assert.Contains("nl", languages);
        Assert.All(languages, language => Assert.True(LanguageTag.IsValid(language), $"Returned: {language}"));
    }

    [Theory]
    [InlineData("nl, NL;q=0.5", new[] { "nl" })]
    [InlineData("fr;q=0.4, nl-be, nl-BE;q=0.9", new[] { "nl-be", "fr" })]
    public void GetAcceptLanguages_WhenALanguageRepeats_KeepsItsFirstEntryIgnoringCase(string header, string[] expected)
    {
        HttpRequest request = Request(header);

        Assert.Equal(expected, request.GetAcceptLanguages());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("*")]
    [InlineData("nl;q=0")]
    [InlineData("not a language")]
    public void GetAcceptLanguages_WhenNoEntryIsUsable_ReturnsAnEmptyList(string? header)
    {
        HttpRequest request = Request(header);

        Assert.Empty(request.GetAcceptLanguages());
    }

    [Theory]
    [InlineData("nl", "nl")]
    [InlineData("nl;q=0.2, fr;q=0.9", "fr")]
    [InlineData("*, en_US, de-CH;q=0.7", "de-CH")]
    public void GetAcceptLanguage_WhenTheHeaderHasAUsableEntry_ReturnsTheMostPreferred(string header, string expected)
    {
        HttpRequest request = Request(header);

        Assert.Equal(expected, request.GetAcceptLanguage());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("*")]
    [InlineData("nl;q=0")]
    public void GetAcceptLanguage_WhenNoEntryIsUsable_ReturnsNull(string? header)
    {
        HttpRequest request = Request(header);

        Assert.Null(request.GetAcceptLanguage());
    }

    private static HttpRequest Request(string? acceptLanguage)
    {
        DefaultHttpContext context = new();

        if (acceptLanguage is not null)
        {
            context.Request.Headers.AcceptLanguage = acceptLanguage;
        }

        return context.Request;
    }
}
