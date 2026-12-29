using System.Text.RegularExpressions;

namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ComparisonPatternRequest
{
    [Regex("^[a-z]+$", RegexOptions.IgnoreCase)]
    public string? Tag { get; init; }

    [Regex("^[a-z]+$")]
    public string? Slug { get; init; }

    [Regex("^[a-z]+$", RegexOptions.None, "lowercase letters")]
    public string? Code { get; init; }

    [Regex("^(\\w+\\s?)*$", RegexOptions.None, null, 0.001)]
    public string? Words { get; init; }

    [NotRegex("^admin-", RegexOptions.None, "names starting with admin-")]
    public string? Handle { get; init; }

    [NotRegex("^admin-")]
    public string? Username { get; init; }
}
