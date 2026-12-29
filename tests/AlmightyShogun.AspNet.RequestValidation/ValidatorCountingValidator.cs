namespace AlmightyShogun.AspNet.RequestValidation.Tests;

// Counts its Rules calls per instance, so a test sees that rebuilding replaces the rules instead of adding to them.
public sealed class ValidatorCountingValidator : Validator<ValidatorCountingRequest>
{
    public int RulesCalls { get; private set; }

    protected override void Rules()
    {
        RulesCalls++;

        RuleFor(request => request.Count).Min(1);
    }
}
