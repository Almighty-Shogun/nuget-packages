namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ComparisonUnconvertibleInRequest
{
    [NotIn("abc")]
    public int Level { get; init; }
}
