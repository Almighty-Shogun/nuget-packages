namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class RequestValidatorBaseRequestValidator : Validator<RequestValidatorBaseRequest>
{
    protected override void Rules() => RuleFor(request => request.Name).Min(5);
}
