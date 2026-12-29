namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class RequestValidatorMergedRequest
{
    [Max(3)]
    public string? Name { get; init; }
}
