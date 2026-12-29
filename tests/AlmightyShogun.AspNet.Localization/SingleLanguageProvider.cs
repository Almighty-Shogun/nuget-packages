namespace AlmightyShogun.AspNet.Localization.Tests;

public sealed class SingleLanguageProvider(string language) : ILanguageProvider
{
    public string GetLanguage() => language;
}
