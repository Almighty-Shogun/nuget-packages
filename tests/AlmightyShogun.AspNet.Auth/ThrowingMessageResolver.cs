using AlmightyShogun.AspNet.Localization;

namespace AlmightyShogun.AspNet.Auth.Tests;

public sealed class ThrowingMessageResolver : IMessageResolver
{
    public string Resolve(string key) => throw new InvalidOperationException("No messages are loaded.");

    public string Resolve(string key, IReadOnlyList<object?> parameters) => throw new InvalidOperationException("No messages are loaded.");

    public string ResolveLanguage() => "en";
}
