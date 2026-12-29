namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class CustomRuleRequest
{
    [CustomRule<CustomRuleUniqueRule>]
    public string? Email { get; init; }

    [CustomRuleUnique]
    [CustomRule<CustomRuleAnyValueRule>]
    public string? Alias { get; init; }
}
