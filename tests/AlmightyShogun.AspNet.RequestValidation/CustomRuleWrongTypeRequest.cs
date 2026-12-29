namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class CustomRuleWrongTypeRequest
{
    [CustomRule<CustomRuleUniqueRule>]
    public string? Email { get; init; }
}
