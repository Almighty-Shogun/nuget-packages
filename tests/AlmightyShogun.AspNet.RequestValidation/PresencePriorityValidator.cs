namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class PresencePriorityValidator : Validator<PresencePriorityRequest>
{
    protected override void Rules()
    {
        RuleFor(request => request.Value).Prohibited();
    }
}
