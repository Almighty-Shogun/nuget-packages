namespace AlmightyShogun.AspNet.RequestValidation.Tests;

public sealed class ConditionalPresenceEmptyValuesValidator : Validator<ConditionalPresenceRequest>
{
    protected override void Rules()
    {
        RuleFor(request => request.Value).ProhibitedIf(request => request.Mode);
    }
}
