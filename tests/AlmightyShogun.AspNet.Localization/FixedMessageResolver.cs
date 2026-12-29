namespace AlmightyShogun.AspNet.Localization.Tests;

public sealed class FixedMessageResolver : IMessageResolver
{
    public string Resolve(string key) => "fixed";

    public string Resolve(string key, IReadOnlyList<object?> parameters) => "fixed";

    public string ResolveLanguage() => "fixed";
}
