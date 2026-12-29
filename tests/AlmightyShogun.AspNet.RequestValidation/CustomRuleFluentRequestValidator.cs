namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class CustomRuleFluentRequestValidator : Validator<CustomRuleFluentRequest>
{
    protected override void Rules() => RuleFor(request => request.Email).Required().Email().CustomRule<CustomRuleFluentRule>();
}
