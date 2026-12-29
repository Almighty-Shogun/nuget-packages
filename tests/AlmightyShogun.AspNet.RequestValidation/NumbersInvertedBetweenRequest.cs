namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class NumbersInvertedBetweenRequest
{
    [Between(5, 1)]
    public object? Value { get; init; }
}
