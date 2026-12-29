namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class StringsEmptyDoesNotRequest
{
    [DoesNotContain]
    public string? Value { get; init; }
}
