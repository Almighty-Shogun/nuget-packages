using AlmightyShogun.AspNet.Localization;

namespace AlmightyShogun.AspNet.Auth.Credentials.Tests;

// Echoes the key, so a test sees which message the package asked for.
public sealed class KeyMessageResolver : IMessageResolver
{
    public string Resolve(string key) => key;

    public string Resolve(string key, IReadOnlyList<object?> parameters) => $"{key}({parameters.Count})";

    public string ResolveLanguage() => "en";
}
