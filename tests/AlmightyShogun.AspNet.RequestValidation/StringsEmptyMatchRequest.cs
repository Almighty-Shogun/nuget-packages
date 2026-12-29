namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class StringsEmptyMatchRequest
{
    [StartsWith]
    public string? Value { get; init; }
}
