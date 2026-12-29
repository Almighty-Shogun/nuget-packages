namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class RequestValidatorMergedRequestValidator : Validator<RequestValidatorMergedRequest>
{
    protected override void Rules() => RuleFor(request => request.Name).Alpha().Required();
}
