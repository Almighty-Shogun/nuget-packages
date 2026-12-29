namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ComparisonEmptyAcceptedIfRequest
{
    public bool Newsletter { get; init; }

    [AcceptedIf("Newsletter")]
    public object? Marketing { get; init; }
}
