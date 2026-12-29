namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ComparisonNullConditionRequest
{
    public string? Coupon { get; init; }

    [AcceptedIf("Coupon", null)]
    public object? Terms { get; init; }

    [DeclinedIf("Coupon", null)]
    public object? Tracking { get; init; }
}
