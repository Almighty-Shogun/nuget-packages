using System.Collections.ObjectModel;

namespace AlmightyShogun.AspNet.Localization.Tests;

internal sealed class FakeMessageProvider : IMessageProvider
{
    public List<string> RequestedLanguages { get; } = [];

    private readonly Dictionary<string, IReadOnlyDictionary<string, string>> _languages = new(StringComparer.OrdinalIgnoreCase);

    public FakeMessageProvider With(string language, Dictionary<string, string> messages)
    {
        _languages[language] = messages;

        return this;
    }

    public IReadOnlyDictionary<string, string> GetMessages(string language)
    {
        RequestedLanguages.Add(language);

        return _languages.GetValueOrDefault(language) ?? ReadOnlyDictionary<string, string>.Empty;
    }
}
