namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ComparisonWhitespaceDateInRequest
{
    [In(" 2026-01-01")]
    public DateTime? StartsAt { get; init; }
}
