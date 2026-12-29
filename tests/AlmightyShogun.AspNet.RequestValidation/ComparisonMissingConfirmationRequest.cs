namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ComparisonMissingConfirmationRequest
{
    [Confirmed]
    public string? Secret { get; init; }
}
