using AlmightyShogun.AspNet.Localization;

namespace AlmightyShogun.AspNet.Auth.Tests;

public sealed class PrefixMessageResolver : IMessageResolver
{
    public string Resolve(string key) => $"resolved:{key}";

    public string Resolve(string key, IReadOnlyList<object?> parameters) => $"resolved:{key}";

    public string ResolveLanguage() => "en";
}
