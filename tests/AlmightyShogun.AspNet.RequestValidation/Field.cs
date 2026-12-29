namespace AlmightyShogun.AspNet.RequestValidation.Tests;

// A request with one value of the type a fluent rule is tested on, and a second value for rules that compare two fields.
public sealed class Field<T>
{
    public T? Value { get; init; }

    public object? Other { get; init; }
}
