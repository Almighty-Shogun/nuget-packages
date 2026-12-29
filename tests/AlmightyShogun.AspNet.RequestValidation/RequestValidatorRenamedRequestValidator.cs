namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class RequestValidatorRenamedRequestValidator : Validator<RequestValidatorRenamedRequest>
{
    protected override void Rules() => RuleFor(request => request.LastName).Required();
}
