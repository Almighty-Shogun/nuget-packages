namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class NumbersAttributeRequest
{
    [Min(3)]
    public object? Min { get; init; }

    [Max(3)]
    public object? Max { get; init; }

    [Size(3)]
    public object? Size { get; init; }

    [Digits(4)]
    public object? Digits { get; init; }

    [Numeric]
    public object? Numeric { get; init; }

    [Integer]
    public object? Integer { get; init; }

    [Decimal(2)]
    public object? Decimal { get; init; }

    [Between(1, 5)]
    public object? Between { get; init; }

    [LessThan(3)]
    public object? LessThan { get; init; }

    [Min(0.1)]
    public object? MinTenth { get; init; }

    [MinDigits(3)]
    public object? MinDigits { get; init; }

    [MaxDigits(3)]
    public object? MaxDigits { get; init; }

    [MultipleOf(0.5)]
    public object? MultipleOf { get; init; }

    [Min(2.5)]
    public object? MinFraction { get; init; }

    [GreaterThan(3)]
    public object? GreaterThan { get; init; }

    [Between(0.1, 0.3)]
    public object? BetweenTenths { get; init; }

    [DigitsBetween(2, 4)]
    public object? DigitsBetween { get; init; }

    [MultipleOf(0.1)]
    public object? MultipleOfTenth { get; init; }

    [LessThanOrEqual(3)]
    public object? LessThanOrEqual { get; init; }

    [GreaterThanOrEqual(3)]
    public object? GreaterThanOrEqual { get; init; }
}
