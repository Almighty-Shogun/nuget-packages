namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ComparisonEmptyArrayKeysRequest
{
    [RequiredArrayKeys]
    public Dictionary<string, string>? Address { get; init; }
}
