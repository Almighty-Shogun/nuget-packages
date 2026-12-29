namespace AlmightyShogun.AspNet.Localization.Tests;

public sealed class FixedLanguageProvider(params string[] languages) : ILanguageProvider
{
    public string GetLanguage() => languages[0];

    public IReadOnlyList<string> GetLanguages() => languages;
}
