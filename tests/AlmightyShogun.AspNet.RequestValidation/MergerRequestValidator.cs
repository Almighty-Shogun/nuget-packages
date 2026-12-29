namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class MergerRequestValidator : Validator<MergerRequest>
{
    protected override void Rules()
    {
        RuleFor(request => request.Code).Min(3).Max(5);
        RuleFor(request => request.Code).Max(4);
    }
}
