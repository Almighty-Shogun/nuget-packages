namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class CustomRuleUniqueAttribute : CustomRuleAttribute
{
    protected override Type CreateCustomRule() => CustomRule<CustomRuleAliasRule>();
}
