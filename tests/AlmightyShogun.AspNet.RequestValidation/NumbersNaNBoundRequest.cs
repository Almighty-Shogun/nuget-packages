namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class NumbersNaNBoundRequest
{
    [Min(double.NaN)]
    public object? Value { get; init; }
}
