namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ComparisonWhitespaceDateOffsetNotInRequest
{
    [NotIn("2026-01-01 ")]
    public DateTimeOffset? StartsAt { get; init; }
}
