namespace AlmightyShogun.AspNet.Core.Tests;

public sealed class UserAgentTests
{
    private const string _chromeOnWindows =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36";

    private const string _safariOnIPhone =
        "Mozilla/5.0 (iPhone; CPU iPhone OS 17_1 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.1 Mobile/15E148 Safari/604.1";

    private const string _googlebot = "Mozilla/5.0 (compatible; Googlebot/2.1; +http://www.google.com/bot.html)";

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t")]
    public void Parse_WhenTheHeaderIsMissingOrBlank_ReturnsUnknownValues(string? header)
    {
        UserAgent userAgent = UserAgent.Parse(header!);

        Assert.Equal(new UserAgent { Browser = "Unknown", Os = "Unknown", Device = "Unknown", IsBot = false }, userAgent);
    }

    [Fact]
    public void Parse_WhenTheHeaderIsADesktopBrowser_ReturnsTheFamiliesAndMajorVersions()
    {
        UserAgent userAgent = UserAgent.Parse(_chromeOnWindows);

        Assert.Equal(new UserAgent { Browser = "Chrome 120", Os = "Windows 10", Device = "Other", IsBot = false }, userAgent);
    }

    [Fact]
    public void Parse_WhenTheHeaderIsAMobileBrowser_ReturnsTheDevice()
    {
        UserAgent userAgent = UserAgent.Parse(_safariOnIPhone);

        Assert.Equal(new UserAgent { Browser = "Mobile Safari 17", Os = "iOS 17", Device = "iPhone", IsBot = false }, userAgent);
    }

    [Fact]
    public void Parse_WhenTheHeaderIsACrawler_FlagsItAsABot()
    {
        UserAgent userAgent = UserAgent.Parse(_googlebot);

        Assert.True(userAgent.IsBot);
        Assert.Equal("Spider", userAgent.Device);
    }

    [Fact]
    public void Parse_WhenTheHeaderIsUnrecognized_ReturnsTheParserFallbackWithoutAVersion()
    {
        UserAgent userAgent = UserAgent.Parse("not-a-browser");

        Assert.Equal(new UserAgent { Browser = "Other", Os = "Other", Device = "Other", IsBot = false }, userAgent);
    }
}
