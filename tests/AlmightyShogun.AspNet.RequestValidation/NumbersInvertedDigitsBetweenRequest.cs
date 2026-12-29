namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class NumbersInvertedDigitsBetweenRequest
{
    [DigitsBetween(5, 1)]
    public object? Value { get; init; }
}
