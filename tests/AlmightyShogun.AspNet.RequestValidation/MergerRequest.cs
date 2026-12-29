namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class MergerRequest
{
    [CustomRule<MergerCountingRule>]
    [CustomRule<MergerCountingRule>]
    public string? Name { get; init; }

    [Min(3)]
    public string? Code { get; init; }
}
