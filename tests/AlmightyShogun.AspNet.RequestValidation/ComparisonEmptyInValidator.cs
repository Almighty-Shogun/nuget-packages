namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ComparisonEmptyInValidator : Validator<Field<string>>
{
    protected override void Rules()
    {
        RuleFor(request => request.Value)
            .In();
    }
}
