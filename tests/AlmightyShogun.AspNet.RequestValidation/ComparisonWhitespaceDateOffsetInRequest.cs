namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ComparisonWhitespaceDateOffsetInRequest
{
    [In("2026-01-01 ")]
    public DateTimeOffset? StartsAt { get; init; }
}
