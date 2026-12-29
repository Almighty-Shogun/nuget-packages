namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ValidatorOperatorValidator : Validator<ValidatorOperatorRequest>
{
    protected override void Rules() => RuleFor(request => !request.IsActive).Accepted();
}
