namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class DateInvalidLiteralRequest
{
    [After("not a date")]
    public string? EndsAt { get; init; }
}
