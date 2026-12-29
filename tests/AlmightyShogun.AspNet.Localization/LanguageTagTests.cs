using System.Text.RegularExpressions;

namespace AlmightyShogun.AspNet.Localization.Tests;

public sealed class LanguageTagTests
{
    [Theory]
    [InlineData("en")]
    [InlineData("EN")]
    [InlineData("fil")]
    [InlineData("nl-BE")]
    [InlineData("zh-Hant-TW")]
    [InlineData("de-CH-1901")]
    [InlineData("en-abcdefgh")]
    public void IsValid_WhenTheTagIsWellFormed_ReturnsTrue(string language)
    {
        Assert.True(LanguageTag.IsValid(language), $"Rejected: {language}");
    }

    [Theory]
    [InlineData("")]
    [InlineData("e")]
    [InlineData("engl")]
    [InlineData("en-")]
    [InlineData("en-a")]
    [InlineData("en_US")]
    [InlineData("en-abcdefghi")]
    [InlineData("*")]
    [InlineData("..")]
    [InlineData("../en")]
    [InlineData("en/../fr")]
    [InlineData("en\\fr")]
    [InlineData(" en")]
    [InlineData("en\n")]
    public void IsValid_WhenTheTagIsMalformed_ReturnsFalse(string language)
    {
        Assert.False(LanguageTag.IsValid(language), $"Accepted: {language}");
    }

    [Theory]
    [InlineData("en", true)]
    [InlineData("../en", false)]
    public void Pattern_WhenUsedAsARegularExpression_MatchesLikeIsValid(string language, bool expected)
    {
        Assert.Equal(expected, Regex.IsMatch(language, LanguageTag.Pattern));
    }
}
