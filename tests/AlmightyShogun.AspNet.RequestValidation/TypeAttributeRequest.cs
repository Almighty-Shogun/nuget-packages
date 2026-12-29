namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class TypeAttributeRequest
{
    [String]
    public object? Text { get; init; }

    [Boolean]
    public object? Flag { get; init; }

    [Array]
    public object? Items { get; init; }

    [List]
    public object? Values { get; init; }

    [Enum]
    public TypeColor? Color { get; init; }

    [Enum<TypeColor>]
    public object? ColorName { get; init; }

    [Enum]
    public string? NotAnEnum { get; init; }

    [Enum(typeof(TypeColor))]
    public object? ColorValue { get; init; }
}
