namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class DescriberFluentRequestValidator : Validator<DescriberFluentRequest>
{
    protected override void Rules() => RuleFor(request => request.Email).Required().Email();
}
