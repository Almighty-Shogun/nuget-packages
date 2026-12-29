namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class DateBlankFormatRequest
{
    [DateFormat(" ")]
    public string? Birth { get; init; }
}
