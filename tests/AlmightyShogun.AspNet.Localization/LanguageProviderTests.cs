using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace AlmightyShogun.AspNet.Localization.Tests;

public sealed class LanguageProviderTests
{
    [Fact]
    public void GetLanguage_WhenTheRequestAcceptsLanguages_ReturnsTheMostPreferred()
    {
        LanguageProvider provider = Provider("nl;q=0.5, fr");

        Assert.Equal("fr", provider.GetLanguage());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("*")]
    [InlineData("en_US")]
    public void GetLanguage_WhenTheRequestHasNoUsableLanguage_ReturnsTheDefaultLanguage(string? acceptLanguage)
    {
        LanguageProvider provider = Provider(acceptLanguage, "nl-BE");

        Assert.Equal("nl-BE", provider.GetLanguage());
    }

    [Fact]
    public void GetLanguage_WhenThereIsNoRequest_ReturnsTheDefaultLanguage()
    {
        LanguageProvider provider = new(new HttpContextAccessor(), Options.Create(new LocalizationOptions { DefaultLanguage = "de" }));

        Assert.Equal("de", provider.GetLanguage());
    }

    [Fact]
    public void GetLanguages_WhenTheRequestAcceptsLanguages_ReturnsThemInPreferenceOrder()
    {
        LanguageProvider provider = Provider("nl;q=0.5, fr, *, de;q=0");

        Assert.Equal(["fr", "nl"], provider.GetLanguages());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("*")]
    [InlineData("nl;q=0")]
    public void GetLanguages_WhenTheRequestHasNoUsableLanguage_ReturnsOnlyTheDefaultLanguage(string? acceptLanguage)
    {
        LanguageProvider provider = Provider(acceptLanguage, "nl-BE");

        Assert.Equal(["nl-BE"], provider.GetLanguages());
    }

    [Fact]
    public void GetLanguages_WhenThereIsNoRequest_ReturnsOnlyTheDefaultLanguage()
    {
        LanguageProvider provider = new(new HttpContextAccessor(), Options.Create(new LocalizationOptions { DefaultLanguage = "de" }));

        Assert.Equal(["de"], provider.GetLanguages());
    }

    [Fact]
    public void GetLanguages_WhenAnImplementationDefinesOnlyGetLanguage_ReturnsThatLanguage()
    {
        ILanguageProvider provider = new SingleLanguageProvider("nl");

        Assert.Equal(["nl"], provider.GetLanguages());
    }

    private static LanguageProvider Provider(string? acceptLanguage, string defaultLanguage = "en")
    {
        DefaultHttpContext context = new();

        if (acceptLanguage is not null)
        {
            context.Request.Headers.AcceptLanguage = acceptLanguage;
        }

        HttpContextAccessor accessor = new() { HttpContext = context };

        return new LanguageProvider(accessor, Options.Create(new LocalizationOptions { DefaultLanguage = defaultLanguage }));
    }
}
