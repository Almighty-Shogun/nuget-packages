using System.Collections;
using System.Globalization;
using AlmightyShogun.AspNet.Localization;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

// Echoes the key and its parameters, so a test sees which message the package asked for: "validation.min.string(8)".
public sealed class EchoMessageResolver : IMessageResolver
{
    public string Resolve(string key) => key;

    public string Resolve(string key, IReadOnlyList<object?> parameters)
        => parameters.Count is 0 ? key : $"{key}({string.Join(", ", parameters.Select(Format))})";

    public string ResolveLanguage() => "en";

    private static string Format(object? parameter) => parameter switch
    {
        null => "null",
        string text => text,
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        IEnumerable values => $"[{string.Join(", ", values.Cast<object?>().Select(Format))}]",
        _ => parameter.ToString() ?? ""
    };
}
