namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class DateWhitespaceLiteralRequest
{
    [After(" 2026-01-01")]
    public string? EndsAt { get; init; }
}
