namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class DescriberGenericRequest
{
    [Enum<TypeColor>]
    public string? Color { get; init; }

    [CustomRule<CustomRuleAnyValueRule>]
    public string? Alias { get; init; }
}
