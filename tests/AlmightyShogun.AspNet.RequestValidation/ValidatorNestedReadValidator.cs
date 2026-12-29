namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ValidatorNestedReadValidator : Validator<ValidatorNestedReadRequest>
{
    protected override void Rules() => RuleFor(request => request.Item!.Name).Required();
}
