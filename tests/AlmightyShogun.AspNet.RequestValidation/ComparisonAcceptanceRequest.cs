namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ComparisonAcceptanceRequest
{
    public bool Minor { get; init; }

    [Accepted]
    public object? Terms { get; init; }

    public bool Newsletter { get; init; }

    [DeclinedIf("Minor", true)]
    public object? Alcohol { get; init; }

    [Declined]
    public object? Tracking { get; init; }

    [AcceptedIf("Newsletter", true)]
    public object? Marketing { get; init; }
}
