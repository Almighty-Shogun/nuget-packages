namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ValidatorBoxedReadValidator : Validator<ValidatorBoxedReadRequest>
{
    protected override void Rules() => RuleFor<object>(request => request.Count).Min(3);
}
