namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class DateRequest
{
    [Date]
    public object? Day { get; init; }

    [DateFormat("yyyy-MM-dd")]
    public object? Birth { get; init; }

    public object? Reference { get; init; }

    [After("2026-07-20T10:00:00")]
    public object? AfterValue { get; init; }

    [After("Reference", ComparisonTarget.Field)]
    public object? AfterField { get; init; }

    [Before("2026-07-20T10:00:00")]
    public object? BeforeValue { get; init; }

    [DateEquals("2026-07-20T01:00:00+02:00")]
    public object? EqualsValue { get; init; }

    [Before("Reference", ComparisonTarget.Field)]
    public object? BeforeField { get; init; }

    [DateEquals("Reference", ComparisonTarget.Field)]
    public object? EqualsField { get; init; }

    [AfterOrEqual("2026-07-20T10:00:00")]
    public object? AfterOrEqualValue { get; init; }

    [AfterOrEqual("Reference", ComparisonTarget.Field)]
    public object? AfterOrEqualField { get; init; }

    [BeforeOrEqual("2026-07-20T10:00:00")]
    public object? BeforeOrEqualValue { get; init; }

    [BeforeOrEqual("Reference", ComparisonTarget.Field)]
    public object? BeforeOrEqualField { get; init; }
}
