namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ComparisonInvalidRegexRequest
{
    [Regex("(")]
    public string? Slug { get; init; }
}
