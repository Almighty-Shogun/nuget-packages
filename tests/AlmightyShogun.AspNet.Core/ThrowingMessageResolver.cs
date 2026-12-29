using AlmightyShogun.AspNet.Localization;

namespace AlmightyShogun.AspNet.Core.Tests;

public sealed class ThrowingMessageResolver : IMessageResolver
{
    public string Resolve(string key) => throw new InvalidOperationException("The message cannot be resolved.");

    public string Resolve(string key, IReadOnlyList<object?> parameters) => throw new InvalidOperationException("The message cannot be resolved.");

    public string ResolveLanguage() => "en";
}
